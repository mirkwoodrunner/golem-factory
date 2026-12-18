# Golem Factory: playtest of the polish features

**Runnable** (written 2026-12-18). The `polish-ideas-and-order` work built the following features, each checked by a
scenario but none played by hand:

- the HUD
- the city around the workshop, and its civic extras
- layouts and crossings
- day and night
- the finale
- golems with character
- photo mode and milestones
- updates

This script plays each one on purpose, in an order that needs only three starts. It judges how each feature looks and
feels, not the game's pacing: `phase-2-playtest.md` and `full-playthrough.md` time the chapters.

---

## Who and how

1. **Anyone who has played before**, the developer included. Each section says what to do; the player doesn't need to
   find it unaided.
2. **Playtest mode on** (`"playtest": true` in `godot/data/sandbox.json`), so the title offers **Start at chapter** and
   the report writes. Run the **mono** Godot build. A grey screen with "No loader found for resource: …cs" in the log
   means the standard build was used.
3. **Settings as they ship.** Before starting, open **Settings** from the title. Set the UI scale to 1×, then select
   **Reset keys**. Turn **Day and night** on and **Reduced motion** off.
4. **Quitting writes over the Autosave.** To keep a game that is only there, load it and save it into a slot first.
5. **Write a note at each "Look for" line** that isn't so, with the section's number. A frame helps: take one with
   photo mode (section 7) or the system's own screenshot key.

## 1. The title and updates

From the title screen:

1. Find the version in the bottom right corner. **Look for:** "Version 0.1.0 · from the project", readable over the
   moving factory behind it.
2. Select **Settings**. **Look for:** an **Updates** section at the end of the left column, with no scrollbar beside the
   column. Run from the project, it says this copy doesn't update itself.
3. Close Settings with Escape.

Updating itself is only possible in an exported build with a release key. `docs/testers.md` is that test, on the Deck or
a friend's PC.

## 2. The HUD: chapters 1 and 2

Select **New game**.

1. **Look for**, before touching anything:
   - Top left: the steam dial and the clock.
   - Top right: the tower's card.
   - Bottom centre: the tool rack.
   - Bottom left: the pack glance.

   Nothing overlaps, and every word can be read at arm's length.
2. Follow the guide until the first golem works. **Look for:** the guide's plate docks under the city's column, never
   over it. Its arrow points at the thing the step names.
3. Press a number key for a building the pack can't pay for. **Look for:** its tile dimmed on the rack. The plate over
   the rack says what is short.
4. Let a golem run out of input. **Look for:** a grey mood on the golem and nothing red on the HUD. Then block its
   output: red, and an alert plate under the clock. Click the plate: the camera glides to the golem.
5. Watch the clock's hands for a minute. **Look for:** they tell the city's hour, which matches the light.

## 3. Day and night

Keep the game from section 2 running at 4× until dusk. The day is 24 minutes long, so at 4× a whole day takes six real
minutes.

1. **Look for**, as the light falls:
   - The sconces and the street's lamps light at dusk.
   - The carts' lanterns light.
   - No light anywhere is blue: blue means no steam.
2. **Look for:** at night, the golems' moods and badges still read clearly against the dark.
3. At dawn, select **Settings** > **Day and night** and turn it off. **Look for:** day at once.

Turn **Day and night** on again before going on.

## 4. Golems with character

In the same game:

1. Stand away from a golem that waits for input. **Look for:** its habit, a small movement of its own, unlike a working
   golem's stroke.
2. Walk past it. **Look for:** one greeting, a short chirp in its own voice. It comes once a visit, and never from a red
   or blue golem.
3. Point at it. **Look for:** its card says how long it has served and what it has made.
4. Open its Workbench. Click the name plate under its picture, type a name, and press Enter. Then try the die beside the
   plate. **Look for:** the name, with the golem's number kept ("Rusty #4"), in its card and in an alert about it.

## 5. Layouts, crossings, pick and undo

Quit to the title, select **Start at chapter**, and choose chapter 6 with Left and Right.

1. Point at a working building and press **Q**. **Look for:** that building's tool in hand, facing the same way. Press
   Escape.
2. Build something, then press **Z**. **Look for:** it comes back down, refunded in full. **Z** again undoes the step
   before.
3. Press **C** and drag a box over a working line, golems included. Move the copy to open floor, press **R** to turn it,
   and click to stamp it. **Look for:**
   - The ghost shows each piece's own picture in one colour.
   - The plate's price counts only what isn't standing yet.
   - The copy works, its golems programmed as the originals.
4. Stamp a copy where the pack can't pay for all of it. **Look for:** grey outlines for what's missing. Bring the goods,
   then press **E** at an outline. **Look for:** the rest is built, and its golems start only when the line is whole.
5. Open the Management screen's **Patents** tab. Keep the layout, rename it, and stamp it from there.
6. Drag a steam pipe across a belt. **Look for:**
   - The pipe passes under the belt.
   - Goods still ride over it.
   - Steam reaches the far side.

## 6. The city

In the chapter 6 game:

1. Walk out of the workshop's front onto the street. **Look for:**
   - The roof comes on over the workshop.
   - The city's houses come up to full light.
   - Smoke drifts from some chimneys.
2. Walk back in. **Look for:** the roof comes off and the city dims, and its lit windows don't. Stepping back and forth
   on the kerb doesn't flicker.
3. Fill a contract at the City Office. **Look for:** a few windows come on in one part of the city after the notice,
   not behind an open screen.
4. Walk the street to both ends, and the square. **Look for:**
   - The church, the water tower, the tram shed and the gasworks.
   - The fenced lots south of the street, west and east of the square.
   - A barge that crosses the harbour, moors off the gasworks, and sails back.

   Note anything that looks like part of the factory: a crate, a cart or a golem.

## 7. Photo mode and milestones

In the chapter 6 game:

1. Press **P**. **Look for:** the HUD, the guide and the prompts gone. Move with WASD, zoom with the wheel, and turn the
   hour with **[** and **]**.
2. Press **E** to take a picture. **Look for:** a flash, a click, and a note: "Taken · photo N · [H] hang it on the wall".
   Press **H**, then Escape.
3. In the workshop, walk to the back wall. **Look for:** milestone pictures hanging in frames, oldest from the west, and
   the photo after them. Point at one for its caption, and press **E** at it to see it large.

## 8. The finale and the civic works

Quit to the title, select **Start at chapter**, and choose **Guide finished**.

1. If the finale doesn't play at once, open the Management screen's **Ledger**, find its last plaque, and select
   **Watch again**. Watch it through once. **Look for:**
   - The sweep to 8 PM.
   - The eight strokes, with the city's windows lighting.
   - A lantern for each golem, and its own music.
   - The end card's two buttons.
2. Watch it again and hold **Escape**. **Look for:** a circle that fills, then the skip. A tap does nothing.
3. Select **Keep building**. Find the civic works' site in the square, and its first work, **The Tramway**. Build its
   first stage, **The Rails**: it asks for Frame Sections and Casings. **Look for:** rails laid along the lane in front
   of the tram shed, at the street's west end, and a spur from the shed's middle door.
4. If there's time, build **The Trams**. **Look for:** a tram that waits at its stop by the buffer, leaves west, and
   comes back. With the game paused (Space) it stands still.

The Observatory's dome and lens and the Great Bell's belfry and bell follow their stages the same way. The `city-extras`
scenario's captures show each look; judge here only whether the first ones look like the city's own.

## The questions

Ask at the end, and write down the answers as they're said:

1. Which of these would you miss if it were taken out again?
2. Was anything in the way while you were building?
3. Did the city ever look like part of the factory, or the factory like part of the city?
4. Did any text, plate or picture look unfinished next to the rest?

## After the run

The report is in the game's user folder (on Windows, `%APPDATA%\Godot\app_userdata\Golem Factory\`), named
`playtest-report-<date>-<time>.md`. Its header has the version. Keep it with the notes from each section.
