# Photo mode and milestones

**Status: designed 2026-12-17. The user accepted all five recommendations in §7 the same day. All three steps are built: photo mode (§8), the milestones and their pictures (§9), and the wall (§10).** The mockups, kept locally, are `mock-1-wall.png`, `mock-2-photo-mode.png` and
`mock-3-picture.png` in `public/images/photo/`. They're real frames with the new parts painted on by a script.

## The problem

- **The game makes good pictures and keeps none.** The city at dusk, the tower's lanterns and a full factory floor all look their best for a
  moment. Then the HUD, the guide and the badges are drawn over them, and there's no way to keep one.
- **A long game leaves no trace of its own story.** The Ledger records which goods were first made, and the Overview has running totals. Nothing
  says when the first golem was built, when the factory reached 100 golems, or what the floor looked like then.
- **The workshop's back wall is the same in the last hour as in the first.**

## The idea in one paragraph

Photo mode hides everything that isn't the world, lets the player frame a shot and turn the hour, and saves the picture. Milestones are
moments the factory passes, such as the first golem or 10,000 goods made. At each one the game takes a picture of the factory, frames it, and
hangs it on the workshop's back wall. Pressing E at a frame opens the picture large, with its day and what happened, and the arrows go
through the rest. Over a long game the wall becomes the factory's album.

## 0. Invariants

1. **Looks only.** No rule reads a milestone or a photo, and a milestone gives nothing (decision 1). The factory makes the same goods, tick for
   tick, with all of this and without it.
2. **A milestone never interrupts.** No pause, no camera move and no screen. A plain note goes in the Overview's alerts, the way a contract's
   does, and the frame appears on the wall.
3. **Photo mode changes nothing in the factory.** It runs on, or stays paused if the player paused it. The hour it shows is the picture's only:
   the clock keeps its own hour, and leaving gives everything back.
4. **Red still means the player must act.** Badges are hidden in photo mode only while the player chooses, and they come back on leaving.
5. **The pictures belong to the game.** The save keeps which milestones have passed and the names of their pictures. A picture is deleted only
   when no save of its game is left.
6. **Saves are append-only.** An older save has no milestones: its album starts when it's first loaded, as a golem's record does.
7. **Tests and scenarios never touch the real saves, album or Pictures folder.**
8. **The frame budget holds.** A milestone's picture is drawn once by an offscreen view, as a save's picture is. The wall's frames are
   one small sprite each, about 18 in all.

## 1. Photo mode

- **Opening it:** P, or a button on the Management screen, which is how a pad reaches it (every pad button is taken).
- **What goes:** the HUD, the guide, the alerts, the prompts, the build cursor and its ghost. The badges go too, until the player brings them
  back with Y. The Artificer stays, because they're part of the world.
- **The camera:** WASD or the left stick moves it freely within the world, the wheel or the d-pad zooms, and one level closer than Close is
  offered here only.
- **The hour** (decision 5): [ and ], or LB and RB, turn the light through the day. The clock in the HUD and the city's own hour don't move.
- **Taking it:** E or A. The screen flashes white for a moment, the shutter clicks, and a note says "Taken · photo 7 · [H] hang it on the wall".
  The picture is saved without the photo mode's own marks (decision 3 says where).
- **Leaving:** Escape or B. The camera glides back to the player.

## 2. Milestones

Recommended, decision 2 (12 in all):

| Milestone | Its caption |
|---|---|
| The first golem built | Your first golem: Scavenger #1 |
| 10 and 100 golems at work | 100 golems at work |
| 1,000 and 100,000 goods made | 100,000 goods made |
| Each of the tower's first three stages | The tower's Movement is built |
| The tower finished | The first lantern over the square |
| The first contract done | The city's first contract |
| The Docks open | The Docks open |
| One golem with 1,000 goods on its record | Bessie #5 has made 1,000 goods |

- **Each picture is framed where it happened:** the tower's stages at the tower, the first contract at the City Office, the Docks at the
  Docks, and everything else on the workshop floor from above.
- **Its caption** has the day and the hour, what happened and how many golems were at work: "Day 41 · 8:12 PM · 112 golems at work".
- **Creative** has milestones and a wall too.

## 3. The wall

- **The frames hang on the brick above the panelling,** between the lamps: 18 places across the 25 tiles of wall. They move with the wall when the
  workshop grows north.
- **Milestones hang in the order they came,** from the west. A photo the player hangs takes the next free place (decision 4). With the wall
  full, hanging another asks which photo of the player's to take down. A milestone's picture is never taken down.
- **Pointing at a frame** shows its caption on a plate. **E at a frame** opens the picture over the dimmed world. The arrows, or the d-pad,
  go through every frame on the wall, and Escape or B closes it.

## 4. Where the pictures go

- **Milestone pictures** are saved beside the saves, in a folder for that game. They're as large as the screen, about 1 MB each as PNG.
- **The player's photos** go to the folder that decision 3 chooses, at the window's size.
- **A save** names the pictures it has. An older save is given an id for its game the first time it's loaded.

## 5. How it's built

- **Core's `Album/Milestones`** decides when a milestone has passed, from facts the world already has: golems, goods made, the tower's
  stages, contracts, the Docks and the golems' records. It records the day, the hour and the caption. Tests follow every milestone
  without the engine.
- **Core's `Album/Wall`** keeps the places on the wall and which picture is in each.
- **The pictures** come from the view that takes a save's picture (`GameSaves.TakePicture`), given a camera of its own to frame the place.
- **Photo mode** is a mode of the camera (`CameraRigNode`) and a list of what it hides, with the hour through `WorldSky.LookHour`, which the
  finale already uses.
- **How it's checked:** Core tests for each milestone, the wall and the save. A `photo` scenario takes a photo, hangs it, passes a
  milestone, looks at the wall with real input and by pad, and saves and loads. `perf` runs at 112 golems, with
  `--frame-watch` on the frame a picture is taken.

## 6. Steps

Each one is shown to the user before it's committed.

1. **Photo mode** (§1).
2. **Milestones and their pictures** (§2, §4).
3. **The wall** (§3).

**What isn't in it:**

- Steam achievements. There's no store release (`steam-deck-design.md`).
- Filters, stickers or a frame drawn on the photo.
- Sharing from inside the game.

## 7. Decisions (the user's, all five recommendations accepted 2026-12-17)

| # | Question | Recommendation | The other way |
|---|---|---|---|
| 1 | Does a milestone give anything? | **No.** A milestone is a picture and a memory. Rewards would change the pace the economy is tuned to. | A small reward each, such as a voucher. |
| 2 | Which milestones? | **The 12 in §2.** Each marks a step in the factory's story, and they leave 6 of the wall's 18 places for photos. | Fewer, only the big moments, or more, such as the first sale or the workshop's growth, with fewer places for photos. |
| 3 | Where do the player's photos go? | **The computer's Pictures folder, in "Golem Factory",** where a player looks for them. | The game's own data folder, beside the saves. |
| 4 | Can the player hang their own photos? | **Yes,** with H after taking one, in the wall's free places. | Milestones only on the wall. |
| 5 | Can photo mode turn the hour? | **Yes,** in the picture only. The best light is at dusk, and waiting for it at 1x takes up to 24 minutes. | The hour it is. |

## 8. Step 1 as built

- **Core:** `Album/PhotoMode` is the screen: the view's point, the picture's hour, the badges, the note and the flash. It registers with
  `SandboxWorld.Screens` like any full screen, so the HUD, the guide, the rack, the hover card and the player's keys step aside with no
  change to them. `SandboxWorld.OpenPhoto` refuses over another screen, while the finale plays, during the tower's event and on the title.
  The view stays where the player could stand (`FloorLayout.ClampToFloor`), so the city is drawn out to every edge of the screen.
  `Album/PhotoText` has the words and the file's name.
- **The camera:** `CameraFocus.Photo`, with its own levels, `CameraDirector.PhotoZoomLevels`: 2 cells, then the game's four. Photo mode
  starts at the player's zoom, and closing gives the player's own back. The roof follows the view, and a tool in hand doesn't lift it.
- **The hour** is `WorldSky.LookHour`, the finale's hook, set each frame while it's turned and cleared on closing. The city's clock and
  the tower's hands keep the hour it is. With Day and night off, the picture starts at noon and can still be turned.
- **What else goes:** the golems' badges (`SandboxWorld.BadgesHidden`, until B or Y) and the cost popups over a building
  (`InteractionPromptNode`). The tower's event takes the camera and closes photo mode, so the player sees the stage.
- **Keys:** P opens and closes it. P is rebindable, with a row in Settings. Pads open it with Management's Photo button, left of
  Close. In photo mode, WASD or the left stick moves the view, the wheel or the d-pad's Up and Down zooms, [ and ] or L1 and R1 turn the
  hour, B or Y brings the badges, E or A takes, Space or View pauses, and Escape, B or P leaves. [, ] and B aren't reserved, so no
  player's saved keys were taken. If a player bound one of them to moving or taking, that action wins (`PhotoText.MeansItself`).
- **The picture** (`PhotoModeNode`): the marks go for one frame, the frame is drawn, and the screen is saved as PNG, off the main thread, at the window's size to
  `Pictures/Golem Factory`, named by the computer's clock. Without a Pictures folder it goes in the game's own folder, and under a scenario
  in `user://scenario-photos`. Then come the flash (none with Reduced motion), the shutter (`ui.shutter`, synthesized by
  `Tools/Audio/synth_ui.py`) and the note "Taken · photo 7 · in Pictures/Golem Factory".
- **Checked by** `PhotoModeTests` (15) and the `photo` scenario (`docs/scenarios.md`).

## 9. Step 2 as built

- **Core:** `Album/Milestones` has the 12 milestones of decision 2: which the world's facts pass, their titles, their places and the
  picture's frame for each. `Album/MilestoneAlbum` keeps what has passed, in order, and the pictures still to take. The world reads the facts
  twice a second (`SandboxWorld.ReadMilestoneFacts`): the golems on the floor, the goods made, the tower's stages, the contracts done, the
  Docks' gate and the golems' records. Nothing else reads the album. A milestone gives nothing and opens nothing. It puts a note in the
  Overview's alerts, "A milestone: 100 golems at work".
- **Ids are saved:** `first-golem`, `golems-10`, `golems-100`, `goods-1000`, `goods-100000`, `tower-stage-1` to `-3`, `tower-finished`,
  `first-contract`, `docks-open` and `golem-1000`. Never rename one.
- **The captions:** the title ("The tower's Movement is built"), and "Day 41 · 8:12 PM · 112 golems at work" from when it passed. A golem's
  record counts what it made and what it moved, so its title is "Bessie #5: 1,000 goods on its record", not "has made".
- **An older save** has no album. It's given a game id at its load, and its album's first check marks what's already true as passed
  before the album began, with no picture and no note. A new game at a later chapter starts the same way, so the kit's golems don't count.
- **The pictures** (`MilestonePicturesNode`): a view of its own shares the world's canvas, as a save's picture does, framed on the place:
  the whole workshop floor, the tower with room above it for its last stage, the City Office, or the Docks with the water past the quay.
  It draws for two frames, and the PNG, the screen's size, is written off the main thread to `album/<game id>/milestone-<id>.png` beside
  the saves (`user://scenario-saves` under a scenario). A headless run takes none.
- **A picture waits until its place looks as it does from there** (`SandboxWorld.NextPicture`). The floor's waits for the roof to come
  off, because from the street the workshop has its roof on. The square's and the Docks' wait for the city not to be dimmed, which it is
  from inside. None is taken while photo mode turns the hour, during a tower's event, or while the finale plays, except the finished
  tower's, which is taken once the finale's lanterns are burning. The time in the caption is still when it passed. A picture not taken
  before a save is taken after its load.
- **A game's folder goes with its last save:** deleting a slot removes the folder of every game no save names, but the one being played
  (`AlbumFolders.Sweep`). If any save can't be read, nothing is removed.
- **Checked by** `MilestoneTests` (16) and the `photo` scenario's milestone steps.

## 10. Step 3 as built

- **The places:** `Album/AlbumWall` numbers the 18 from the west, one on each north segment without a lamp, and says where each hangs
  on the north wall's line, which moves north with a Floor Expansion. `WallFramesNode` draws a frame on the brick over that point: the
  picture shrunk to 40 by 24 art pixels, the middle of it at the frame's shape, in a dark edge, a pixel of walnut and a brass lip. It joins
  the y-sorted entities just in front of the wall, so a golem on the floor's top row stands in front of it. Each picture is read and shrunk
  off the main thread once a session; until then, and for a milestone whose picture is still to take, the frame shows a bare canvas.
- **What hangs where** (`MilestoneAlbum.Wall`): a milestone hangs in the westmost free place the moment it passes, before its picture is
  taken. One from before the album began has no picture and doesn't hang. A photo of the player's takes the westmost free place too, but
  only one of the places the milestones still to come won't need (`PhotoRoom`): 6 in a new game, more where some had passed before the
  album. So a milestone never takes a photo down, and the design's "with the wall full" is reached by photos alone.
- **Hanging a photo:** after a picture, photo mode's note adds "H hang it on the wall" (X on a pad), for that picture only. H copies it
  into the game's album folder as `photo-<n>.png`, so it goes with the game's saves whatever the player does with their Pictures folder,
  and the note says "Hung on the workshop's wall". With no room, photo mode closes and the wall's view asks "The wall is full: which of
  your photos should the new one take the place of?", starting on the oldest of the player's photos and going through theirs alone. E,
  or A, takes the one shown down, and the new one is hung in its place and shown. A photo taken down keeps its file, because an older save
  of the game still hangs it. With no room and none of the player's photos hung, the note says the free places are kept for the
  milestones to come. A game with nowhere to save, the title's showcase, offers no hanging.
- **Pointing at a frame:** a frame is something E reaches (`InteractionKind.Frame`), from the floor's top rows. Anything built nearer
  is what E means on the wall's row, and [I] passes the frames by. The prompt is the game's own, over the top of the wall: "[E]  Look  -
  Day 3 · Your first golem: Scavenger #1", or "Move closer to look" from a few cells off. The design's plate is this prompt.
- **The picture large** (`Album/WallView`, `WallViewNode`): a full screen over the dimmed world, the picture as large as 78% of the
  screen's width and 66% of its height allow, in a riveted plate, with the title in Jersey and the detail under it. The arrows, A and D or
  the d-pad go through every frame round the wall; Escape, E or B closes it. The keys along the foot say where it is: "Left and Right
  another · 3 of 14 · Escape back". A frame whose picture is still to take says so, and one whose file is gone says it can't be found.
- **The save** keeps each frame's place: a milestone's by its id, a photo's with its number, its detail and its file, and how many photos
  have been hung. A save from step 2 has no wall: its milestones hang in the order they passed. A milestone this build doesn't know still
  hangs, and two frames in one place keep the first.
- **Checked by** `WallTests` (17) and the `photo` scenario's wall steps.
