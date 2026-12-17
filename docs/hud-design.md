# The HUD

**Status: approved 2026-12-15.** The user took every recommendation (§8). All of §7 is built: the font
and the plates, the city's column, the tool rack, the dial, the clock and the alerts, then the pack glance and the sign. The mockups are `mockup-chapter-7.png` and `mockup-tower.png` in `public/images/hud/` (kept
locally, like the art pipeline's other images): a real game frame with the new HUD painted over it. The
numbers on them are made up.

## The problem

The Workbench looks like a brass machine. The view the player spends hours in has near-black boxes of
plain text over it. Read off frames at 1280 x 720, before step 1 (step 2 replaced the first two, step 3 the build bar, step 4 the clock bar, the strip and the gauge, and step 5 answered the last):

| Today | What's wrong |
|---|---|
| Tower panel, 320 x 148 px | From the first minute until chapter 9 it holds one sentence, "Clock Tower site roped off until you build a Zeppelin", and it pushes the guide down over the factory. |
| `Item  Req / Del  Mult` · `x0.66` | Column heads for a programmer. The player has to work out from the multipliers which good is holding the tower back. |
| `TICK 617` · `10 ticks/s` | They fill the left half of the clock bar, and few players need either one. |
| Build bar | Thirteen names and no pictures, at 11 px. Nothing shows what the player can afford until they hover. |
| Alerts strip | The same black plate whether every golem is running or the factory has stopped. |
| Steam gauge | A line of text called a gauge. It reads `0 Coke - 0/min - idle` before there is a boiler. |
| The pack | Nowhere. A player who wants to know whether they have 10 Iron Plate opens a screen. |

## The idea in one paragraph

The HUD becomes instruments on the workshop's wall: a pressure dial, a clock with hands, a blueprint of the
tower that fills in, and a tool rack with pictures of the tools. Each one answers one question at a glance and
says the rest in a short plain sentence. A piece appears when the factory first needs it, so chapter 1
starts almost empty and the HUD grows with the factory.

## 0. Invariants

A pass that touches the HUD keeps all of these.

1. **It only shows.** No HUD piece changes a rule, a price, a key or the order of the build menu. Rows keep
   their keys, because the guide names them ("Shortcut: 5.").
2. **What it says is Core's.** The sentence, the fraction a dial shows, the tone of an alert and whether a
   piece shows are Core readouts with tests. Nodes place and draw.
3. **Colours keep their meanings** (`art-style-bible.md` §5.3). Red: the player must act. Steel blue: no
   steam. Grey: waiting, fine. No plate, dial or tile uses red or steel blue as decoration. The one blue that
   isn't an alarm is the tower's blueprint, on the Workbench's own ground. It's much darker than the no-steam
   badge (lightness 0.17 against 0.39). The `moods` scenario draws the two side by side (`hud-no-steam`).
4. **Nothing is told by colour or picture alone.** A dial has its number, a red alert its sentence, a
   tile its name when held or hovered.
5. **No HUD text under 13 px** at 1280 x 720, and every ink at least 4.5:1 against its plate.
6. **Nothing is cut off.** The alerts strip already fits every sentence it can write, and the
   `management` scenario measures it. Each new plate gets the same check.
7. **Dials and hands run on the factory's clock** and stop when it pauses. Reduced motion sets them
   straight to their value.
8. **The frame budget holds** at 112 golems. The HUD rewrites a label only when its text changes.
   `perf` runs before and after each step.
9. **Text:** never an id, never a copy of a price, only characters the fonts have.
10. **Every control works by mouse, key and pad**, as it does today.
11. **It fits 1280 x 720** with no piece over or under another, in every state, whatever layer each is on.
    Its pieces stay anchored to their edges on a wider or 16:10 canvas.

## 1. Already fixed (2026-12-15)

- The tower's panel named goods by id ("FrameSection"). It says "Frame Section".
- The 4x button hung 22 px off the clock bar. The bar now takes its width from what it holds.
- The alerts strip cut off the cause ("no steam pipe reaches it from a bo..."). It moved under the clock
  bar, where there is room, and widens to its sentence, up to 600 px.
- The guide's plate covered the contract and golem order lines. It docks under them.
- The build menu's card, the bench's panel and the guide's counts read the pack alone, though the Pneumatic
  Post pays too. They ask the wallet.

## 2. The pieces

### 2.1 Steam dial (top left)

**Answers: how long until the fires go out?**

- A brass pressure dial. The needle is Coke in the boilers over the most they have held
  (`TotalPeakCokeStock`, what "low" is already judged by). The bottom quarter of the scale, the same quarter
  that counts as low today, is painted fire orange.
- Beside it, large: `8:30 left`. Under it: `153 Coke · 18 a minute`. With no golem working: `Idle`, over
  `153 Coke · not burning`. With none left: `Out of Coke`, over `The fires are out`. No golem works without steam, so
  that read as idle too.
- Low, the large line turns coral, as the text does today.
- **Appears with the first boiler.** Before that, there's nothing to measure.

### 2.2 Clock (top centre)

**Answers: is time running, and how fast?**

- A clock face on the factory's time. The long hand goes round once a minute and the short one every 12 minutes, which
  tells the city's time (`day-night-design.md` §4), so it
  visibly speeds up at 4x and stops on pause. It replaces the turning gear.
- Beside it, the factory's time, `3:42:10`, then pause and the four speeds. Buttons grow from 32 x 23 to 36 x 32 px.
- Paused, the time reads `Paused` in amber.
- The tick count moves to the clock's hover text, for a player timing a program: "Tick 133,300 · 10 a second", under the city's day
  and hour, "Day 1 · 8:40 PM". It's on a
  small plate under the strip, and the Docks' sign moves down for it.

### 2.3 Alerts strip (under the clock)

**Answers: does anything need me?**

| State | Drawn as |
|---|---|
| No golem stands yet | Nothing |
| All running, or some waiting | Quiet text on a dark wash with no edge: "No golem needs you · 2 waiting for goods." |
| The worst stop is red | A red plate with a "!" |
| The worst stop is only steam | The same plate in steel blue, the colour of the golems' own no-steam badge |

The plate takes the colour of the stop its sentence names. The sentences, the order and the click that looks at the golem
don't change, except that "[!]" is the plate's "!" now. While nothing is stopped, a click there is one on the floor.

### 2.4 The city's column (top right)

**Answers: what am I working toward?** One column, 320 px wide, each piece only as tall as it needs, the next one
moving up under it:

1. **Clock Tower.**
   - *Before it opens:* one 34 px line with a small tower, "Clock Tower · opens with your first Zeppelin". That gives
     chapters 1 to 8 back 116 px of view, and the guide moves up by as much.
   - *While a stage is being built:* a small blueprint of the tower. Built stages are solid and the current one fills
     from the ground up. Beside it, the stage's name, "2 of 4", a progress bar, and
     "42% built · 66% speed". Until the first delivery, the speed reads "waiting for goods". Then a row for each
     good: its icon, name, a bar, and "2 of 3 a min". The good setting the pace is in fire orange while it's short
     of its demand.
   - *Starved:* its row turns coral, and the speed line says "Stopped: needs 3 more Great Cog a minute".
   - *After the tower:* the same card for the civic work under way, with that work's own blueprint. Once every work
     stands, "Clock Tower complete" and where the game goes on. In Creative, what kind of world it is.
2. **Contract**: "City Watch has work at the City Office" until it's taken. Then who asks, and each good's icon, name
   and count: "34 of 35", "2 of 10". 13 of the 18 authored contracts and every endless one ask for two goods, and
   the line before step 2 named only the first unfinished one.
3. **Golem order**: the golem's picture, "Tramway Company wants Pressers" and "1 of 3". One line, or two for the longest
   names.
4. **The guide**, as tall as its step, with its goods as icons, names and counts. Its words, buttons and docking in
   the Workbench don't change.

**How far down it reaches** (the `hud` scenario measures it). At its fullest (a stage asking three goods, the most any
does, a two-good contract and an order on two lines), it ends 588 px down under the longest ordinary step of the guide.
Two cases go further: the guide's last step in a playtest, which prints the report's path (632), and a red note under
a long step (631). The tool rack starts at 636. Step 3 made that room: its pieces are 6 px apart, where they were 8.

### 2.5 Tool rack (bottom centre)

**Answers: what can I build?**

- Thirteen 60 x 60 tiles with the building's own sprite at half size, close to the size it has on the floor. The
  key stays in the corner. The bar is 208 px narrower (844) than the names were, and 18 px taller (76).
- **A building the player can't pay for is dimmed.** It can still be picked up, as now. Tiles ask the wallet
  (`SandboxWorld.Wallet`, the pack and the Post together), as building and the hover card do.
- **The held tool's name and price** sit on a plate above the rack: "Steam Pipe", then Iron Plate's icon, its name and 1.
  Short, the count is coral and says how much there is: "4 of 10". A hovered tile shows the full card as it did, in the
  plate's place, and so does the held tool by pad, which has no pointer.
- **The bench's panel and the guide's arrow** stand above whatever is at the foot of the screen, the rack or the plate.
- Demolish is a drawn wrecking bar.
- **The copy tool has a plate of its own** past the rack (`layouts-design.md`), 76 px square, because what it takes isn't one
  building. Its tile is dim until the first patent. With it in hand, the held tool's plate has a second line under the name:
  what to do, or what the box holds. With a layout in hand it ends in the HUD's one button besides the clock's, **Save layout**.

### 2.6 Pack glance (bottom left)

**Answers: do I have enough on me?**

- Six goods, each its icon and its count, in two rows as tall as the rack. While a tool is held, its price's goods come
  first, one the player has none of at 0. The rest are the goods that changed most recently.
- **A good keeps its place while it's shown**, so the numbers don't shuffle. The first three places are the bottom row, so
  the plate grows up and to the right. A good that's used up stays at a grey 0 until another needs its place.
- There's no room for names, so pointing at a good names it (invariant 4). A pad has no pointer. There the Pack screen has
  the names, as do the held tool's card and its price.
- A click opens the Pack screen. It's hidden while the pack is empty.
- It reads the pack only, never the Post or a crate: it's what's in the player's hands. So it can say 10 Iron Plate while
  the held tool's plate, which counts the Post too, says 11 of 20. No count on it is red, because the Post might pay.

### 2.7 Signs

The Docks' name is on a street sign: a painted board on two chains, as wide as what it says. The tower's stage banner
has had the title font since step 1. Neither changed where it is or when it shows.

## 3. The font

Nine open-licence pixel fonts were compared with today's Liberation Sans (`public/images/hud/fonts.png`), and
checked against the characters the game must be able to print.

- **None has every character.** They miss between 2 and 15, always including one or more of → ≥ █ ░.
- **A pixel font is only right at the size it was drawn for.** Jersey 20 at 20 px drops strokes until an 8 reads as a 0.
  It was drawn for 34.
- **The Jersey family fits at three sizes**, each one font pixel to one screen pixel: Jersey 10 at 19 px, Jersey 15 at 27 and
  Jersey 20 at 34. At 19 px it's clear, has some character, and is about 14% wider than today's 13 px text.

**Decided (§8):** Jersey 10 at 19 px for titles, times and counts, Jersey 15 at 27 px for the stage banner, and
Liberation Sans for every sentence. No other sizes. The 16 characters Jersey lacks (mostly fractions and superscripts) fall
back to Liberation Sans, and `font-glyphs` checks the pair. The licence (OFL) is beside them in `fonts/`.

**As built in step 1** (`HudStyle`):
- **At a UI scale of 1 or more**, the font is drawn once at its own size and scaled with the sprites. Every stroke survives,
  and a text is as wide at each scale. Frames at 1, 1.25, 1.5 and 2 read well.
- **Below 1**, in a window smaller than 1280 x 720, scaling drops strokes until "Coke" reads as "Doke". There the font is
  smoothed.
- **Every digit is as wide as the next**, so a countdown doesn't shuffle what follows it.

## 4. The art

- **The plates (step 1):** a two-pixel brass edge around a dark wood face. `hud_panel_bolted.png` has rivets in its corners, for a
  piece of more than one line. `hud_panel_slim.png` has none, for a single line, where a rivet would sit under the first
  letter. The mockups' dark wooden frame nearly vanished against the dark floor, so the edge is brass.
- **The column's blueprints (step 2):** each is a pair of one size, the building (`hud_blueprint_tower.png`) and its plan in
  pale lines (`hud_blueprint_tower_plan.png`). The card draws the plan, then the building over it up to the height that
  stands. The tower's is its own sprite, reduced. The civic works share a placeholder in the world, so the script
  draws each one here: a tram, an observatory and a bell tower. A work names its pair in its data
  (`civic_works.json`, `blueprint`). The frame is the Workbench's.
- **The rack's pictures (step 3):** `hud_tool_<sprite>.png`, each building's sprite reduced to half size by averaging.
  Dropping every second pixel lost the belt's and the splitter's arrows, so those are drawn again on top. The boiler
  and the mast are a little under half, to stand inside the tile. The wrecking bar is drawn, in plain iron.
- **The instruments (step 4):** `hud_dial_steam.png` and `hud_dial_clock.png`, the faces without their hands;
  `hud_icon_pause.png` and `hud_icon_play.png`; and the alerts strip's `hud_panel_stopped.png` and
  `hud_panel_no_steam.png`, the slim plate with a red or a steel blue face.
- **The street sign (step 5):** `hud_sign.png`, a mahogany board with a bone line round it, on iron chains. It has no
  brass, so it reads as part of the street and not as another instrument.
- **Already there:** goods icons, building sprites, the bolted panel, the buttons and the blueprint grid.
- **Hands and needles are drawn by a shader** (`dial_hands.gdshader`) per art pixel, as the clockwork gear is. A rotated
  picture would leave the pixel grid. It's told where the hands are, not the tick phase: a minute is 600 ticks, which
  doesn't divide the phase's wrap.
- The rest comes from `Tools/Art/generate_hud_art.py`, which draws the HUD's pieces already
  (`art-pipeline-design.md` §9, decision 22), with a review sheet for the user before it's committed.

## 5. Where it lives

- **Core, `Core/UI/`:**
  - `HudColours` (step 1): the plates' face, the buttons and every ink, so a test can measure their contrast.
  - `TowerCard` (step 2): the tower's or civic work's rows, fractions and sentences, from the `ClockTowerReading`
    that exists.
  - `GoodCount` (step 2): a good and "34 of 35", for the contract and the guide. A guide step's count is a
    `StepProgress`: its goods, and words for what isn't a good.
  - `HeldTool` (step 3): the tool in hand, its price good by good, and what stands for a price that is nothing.
  - `PackGlance` (step 5): which six goods, and where. `SandboxWorld` owns it, and a load clears it.
  - `ClockReadout` (step 4): the factory's time, the tick's line and where the hands are.
  - `SteamGaugeUtility` (step 4): the dial's two lines and its needle's share of the scale. `DialNeedle` puts that on the
    face and eases the needle to it.
  - `AlertsStrip.Tone` (step 4): nothing to say, quiet, no steam or stopped.
- **Nodes, `Scripts/UI/`:** every plate, button and title comes from `HudStyle` (step 1). Each piece is its own file.
  `HudColumn` (step 2) stacks the column's, each an `IHudPiece` that draws itself and says how tall it is:
  `HudTowerCard`, `HudContract` and `HudGolemOrder`. The guide docks at `HudColumn.Bottom`. `HudSteamDial`, `HudClock` and `HudAlerts`
  (step 4) are the top strip, and `HudPack` (step 5) the glance. `BuildMenuNode` is the rack and places `HudHeldTool` (step 3). It and `TutorialPanel` keep their behaviour and change their drawing.
- **Saves:** nothing. The HUD reads the world.

## 6. Tests

- **Core:** each readout in §5. `PackGlance` gets the most attention: the held tool's goods first, no shuffling,
  an empty pack. `HudColoursTests` checks the contrast (invariant 5) from the colours.
- **The `hud` scenario** (built in step 1, `scenarios.md`) puts the HUD in every state the game can. In each one it checks that
  no two pieces overlap, on any layer, that no text is cut off, and that only the HUD's fonts are used, at their sizes.
  It finds the longest lines by measuring what the data can say, so a longer name added later is checked too. Step 2
  added the column's: every contract and golem order, the tower as a line, a moving card and a note, and every stage
  starved, its blueprint taller than the last one's. Step 3 added the rack's: tiles dim until the pack or the Post can
  pay, and every tool's plate. Step 4 added a new game with no dial and no strip, the clock pointed at and paused, and the
  dial from its first boiler through full, low and out. The strip's three colours are checked in `moods`, where real
  golems stop. Step 5 added the pack glance: hidden while empty, its goods in place to the pixel as others come, go and run
  out, the held tool's price, the name and the click; and the sign as wide as its words.
- **Eighteen existing scenarios** read the HUD, the build menu or the guide's plate. Each step updates the ones whose
  checks it changes: `accessibility`, `build`, `contracts`, `creative`, `docks`, `endless`, `feel`, `gamepad`,
  `golem-sales`, `guide-ahead`, `hover`, `inventory`, `management`, `playtest-kit`, `settings`, `tick-visuals`, `title` and
  `tutorial`.
- **Frames looked at** for every step, at each UI scale.

## 7. Build order

Each step ships on its own and leaves the HUD whole.

1. **The font and the plates.** The look changes and the layout doesn't. *Built 2026-12-15.* Checking every state found
   text that didn't fit, and only that moved. The contract's line was cut off for the longest names, so it wraps and its
   plate grows a row. The tower panel's rows take the height of their text, because the finished tower's headline ran into
   the line under it. The guide's plate is measured at its width in the chassis rack, where it was too short.
2. **The city's column.** The most space back, and the clearest gain in words. *Built 2026-12-15.* The goods' icons are
   32 px, the size they're drawn at, where the mockups had 24: scaled down, an icon loses pixels. Each has its good's name
   beside it (invariant 4). A label can't be made shorter than its last text, and a wrapped one keeps the height
   of its last width, so each is measured by `HudStyle.HeightAt`. The guide's red note hung over the card vault in the
   Workbench, and takes the guide's width there now.
3. **The tool rack**, with pictures, dimming and the held tool's plate. *Built 2026-12-16.* The plate's goods have their
   names (invariant 4), and a short one its count, so red isn't the only sign. The tile in hand keeps its picture bright
   when the price is short, because a faded one is lost on the lit tile.
4. **The steam dial, the clock and the alert tones.** *Built 2026-12-16.* The quiet line was to have no plate. Over the
   lamp-lit floor it couldn't be read, outlined or not, so it has a wash. The needle takes about a second and a half of factory time to settle on
   a new reading. Paused, it's set straight, so it never disagrees with the number beside it.
5. **The pack glance and the signs.** *Built 2026-12-16.* Each good is on a lighter slot: Coal and Coke are nearly the
   plate's own colour, and with no name beside them they were lost on it.

**Not in this design:**
- **Management's tabs**, which are the same flat black. They're the natural next pass once the font and plates exist.
- **Larger text on the Steam Deck**, which needs screens that reflow (`open-items.md` §3). Invariant 5 raises the
  smallest text from 11 px to 13, and invariant 11 keeps the HUD ready for it.
- **The world's own labels**: badges, prompts and the golem hover card.

## 8. Decisions (the user, 2026-12-15)

1. **The font.** Jersey for titles and numbers, today's font for sentences. Jersey everywhere has more character and is
   more tiring to read at length.
2. **The tower before it opens.** One line, so the goal is always in sight. Showing nothing until chapter 9 is cleaner
   but hides what the game is about.
3. **Names on the tool rack.** Pictures, with the name on the plate above when held or hovered. Names under the
   pictures make the bar about 28 px taller and need text under 13 px.
4. **The pack glance.** Yes. `open-items.md` §4 left it for a playtest to answer, so it's last in the order and easy to
   leave out.
5. **The tick count.** On the clock's hover text. A pad has no hover, so pad players don't see it.
6. **The art.** Script-drawn, like today's HUD pieces.
