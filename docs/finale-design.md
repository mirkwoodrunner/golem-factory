# The finale

**Status: approved 2026-12-17.** The user took the recommendations in §8, and changed the skip to a hold (decision 4). All four steps of §7 are built. The mockups are `mock-1-strike.png`,
`mock-2-lanterns.png` and `mock-3-end-card.png` in `public/images/finale/` (kept locally). The first is a real game frame. The
other two are real frames with the lanterns and the card painted over by a script.

## The problem

Finishing the Clock Tower is the end of a campaign of four to five hours, and the game barely marks it. What happens, from the code:

- **The last stage gets what every stage gets:** 4.4 seconds of camera, a swell, and a banner. It has one more line of
  text than the others.
- **The end screen was never built.** `progression-design.md` §7 and `endless-design.md` §3 both describe one.
- **The player can miss it.** The event doesn't check for open screens, so it plays behind the Workbench if that's what is open.
  Any key skips it, and a player who is busy building is pressing keys.
- **There's no seeing it again.**
- **The tower doesn't tell the time.** Its hands are painted at ten past ten. Since day and night was built, the clock on the HUD
  tells the city's hour and the bell strikes at 8, but the city's own clock is stopped.

## The idea in one paragraph

The last stage is called The Chronometer, so finishing it starts the clock. The hands sweep round to 8 in the evening, and dusk
falls over the city as they go. The tower strikes eight. With each stroke the camera draws back and another ring of windows lights,
until the whole city is awake. Then paper lanterns rise from the square, one for each golem the player has. A card says what the
factory did, and the player goes back to it.

## 0. Invariants

1. **The save keeps running.** The finale is a win, not an end. It takes nothing away, and it gives no goods: the
   endless rungs and contracts open as they do today.
2. **The factory never stops.** Golems work through it, as they do through every stage's event. No golem celebrates, because a
   golem only does what its cards say.
3. **It's seen.** It waits for an open screen to close, and skipping it takes a held key.
4. **It plays once by itself,** and again whenever the player asks. A save from before this, with the tower
   already finished, never plays it on a load.
5. **Looks only,** as with the hour. No rule reads that the finale is playing. It does move the city's hour once (§2).
6. **Nothing flashes.** Windows light in rings a second apart and stay lit, and lanterns glow steadily. Reduced motion has its own version (§5).
7. **No blue on the factory,** as in `day-night-design.md` §0.4.
8. **Rules in Core, on `SandboxWorld`.** Nodes draw. Saves only gain fields.
9. **The frame budget holds** at the widest moment, with 112 lanterns and every window lit.

## 1. What the player sees

| Seconds | What happens |
|---|---|
| 0 to 1.2 | If a screen is open, all of this waits until it closes. The HUD fades out and the camera glides to the tower, which still wears its scaffold. |
| 1.2 to 3.5 | The spire appears with the swell and dust of any stage. The fanfare plays. The banner says "Stage 4 complete · The Chronometer". |
| 3.5 to 7.5 | The tower's hands start to move and sweep forward to 8 PM. The light goes with them: gold, orange, then night. |
| 7.5 to 15.5 | Eight strokes, one a second. With each, the next ring of windows lights, outward from the square. The camera draws back all the while. |
| 15.5 to 22 | Lanterns rise from the square, one for each golem, and drift up over the roofs. |
| 22 on | The card comes up over the city, and stays until the player closes it. The lanterns keep rising behind it. |

When the card closes, the camera goes back to the player in under a second and the HUD returns.

- **The camera goes farther out than the player can:** 21 cells from the middle to the top of the view, where the widest zoom is 15. I tried it
  in the real game: the city fills the frame, and the workshop, the street, the square and the shops are all in it.
- **Holding Escape, or B on a pad, skips to the card.** A circle in the corner fills while the key is down, in about a second, and the finale
  skips when it's full. Letting go early empties it. A tap does nothing, and neither do the other keys, so nobody skips by accident. Escape
  doesn't open the menu while the finale plays. The circle and "Hold Esc to skip" show two seconds in, or as soon as the key goes down.
- **It runs in real seconds** at any game speed, as a stage's event does.

## 2. The hour

- Between 4 AM, when the night starts to lift, and 8 PM, the hands run **forward** to 8 PM, and the city's time moves with them. The player loses some of one day's light and
  nothing else, because no rule reads the hour.
- Between 8 PM and 4 AM it's already night. The hands stay where they are, and the tower strikes eight all the same.
- Either way, the player comes back to a factory at night, with its city lit. If the hands moved, night lasts nine more minutes at 1x.
- With the "keep it day" setting on, the finale borrows a night and gives the day back when the card closes.

## 3. The windows

Today, a finished tower and every contract light 62% of the windows, and no window ever goes out in play
(`city-backdrop-design.md` §3). The last stage lights 3.5% of them, spread over the city. On their own, those are too few to notice from far out.

**For the finale, every window lights, and the city stays up for one night.** At 8 the next morning it goes back to what the
player's contracts have lit. This is the one exception to "no window goes out". Going out in full daylight, when a lit
window is pale, it's hardly seen. The contracts still have windows left to light after it.

## 4. The card

A plate in the HUD's own style, with the title **The Clockwork Metropolis** and the line "The Clock Tower stands, and the city keeps its time."

| Line | From |
|---|---|
| Days in the workshop | The city's time. A save from before day and night counts from when it was first loaded after. |
| Golems at work | The golems on the floor |
| Goods made | The overview's total |
| Patents filed | The Patent Registry |
| Contracts filled | The City Office |
| Windows lit | The city's own count, without the one night's extra |

Then "The city has more work for you: the City Office, beside the tower.", and two buttons, **Keep building** and **Watch again**.

**The Ledger's last plaque is also called The Clockwork Metropolis.** Its pane gets a **Watch again** button, so the finale can be seen at
any time later. A replay borrows the night and the windows, and changes nothing.

## 5. Reduced motion

The camera cuts instead of gliding: to the tower, then to the far view. The hands and the light go to 8 PM in one step. The windows come on
together at the first stroke. The lanterns hang still over the roofs, and the card comes up as usual.

## 6. The tower tells the time

This is worth having without the rest, so it's the first step.

- The hands come off the finished tower's picture, and are drawn in their place from the city's hour. The HUD's clock already works this way.
- At night the clock's face and the lantern in the arch glow, as the City Office's windows do.
- The first three stages have no clock, so they don't change.
- **As built,** `TowerClock` is a child of the finished tower's sprite. `clock_tower_stage4.png` lost its painted hands, and
  `clock_tower_glow.png` is the lit face and lantern, read off that picture by `generate_tower_glow_art.py`. The glow fades in through
  dusk with the shops' light on the lane.

## 7. Steps

Each one is shown to the user in frames before it's committed.

1. **The tower tells the time** (§6). Built 2026-12-17.
2. **The strike:** the event waits for a screen, the hands sweep, dusk falls, the rings light and the camera draws back (§1 to §3). A save
   made in the middle plays it again on load. Two fields: `finaleDue`, and `longNightUntil`, the city's time at which the long night ends. Built 2026-12-17.
3. **The lanterns and the music.** One small picture, drawn by script like the cart's lantern, in one batch as the chimney smoke is. Two
   sounds from the script that makes today's music: one stroke of the bell (built with step 2), and a slow piece of about 25 seconds built on the fanfare's tune. Built 2026-12-17.
4. **The card, and watching again** (§4). Built 2026-12-17.

**How it's checked:** Core tests for the timetable, the hour, the rings, the held skip and letting go early, the wait and the save. A `finale` scenario feeds the last
stage's goods with the Workbench open, then closes it and watches the finale through. It also skips a replay, and saves and loads in the middle. `perf` gets
the far view with 112 lanterns. If it doesn't fit in 16.6 ms, the camera stops nearer.

**What isn't in it:**

- Credits. They need the names the user wants in them, and the Settings screen is a better place.
- Fireworks. They flash, and they're loud in a quiet game.
- A prize. The tower already opens the endless rungs, civic works and city dressing.
- A finale in Creative Mode, which has no tower to finish.

### Step 2 as built (2026-12-17)

Core's `ClockTower/Finale` holds the timetable, and it's one of `SandboxWorld.Screens`. That keeps the player still and hides the HUD for free.

- **The HUD goes at once** rather than fading, as it does for any screen. `HudOverlay` draws the banner and the skip's circle (`HudFinale`) on a
  layer that stays, and stops every key and button while the finale plays.
- **The key that closed the last screen doesn't start the circle.** It has to come up first.
- **The windows in view are shared evenly between the strokes,** a whole house at a time (`CityLights.RingOf`), because rings of one width had some
  with no house in them. The windows past the edge of the view come on with the last stroke.
- **The hands start fast and slow down into 8 PM,** so from any hour the dusk takes most of the sweep.
- **The bell's stroke came forward from step 3:** `amb.tower-stroke`, a placeholder from `synth_music.py`.
- **A save between the strokes** loads with the city unlit, and plays the finale from its start.
- **Measured,** windowed, with the endgame factory running and every window lit: 95% of frames take 15.7 ms or less, where the dressed city from the widest
  zoom takes 15.4. The limit is 16.6.

### Step 3 as built (2026-12-17)

- **The lanterns** are counted as the first is let go, at 15.5 seconds. All have left the square 3.5 seconds later, and by 22 they're over the
  street and the factory's roof. Core's `LanternFlight` says where each one is. When its climb is over, another leaves in its place, so
  they keep rising behind the card. They go out together in 0.8 seconds when the finale ends, so none is left over the factory.
- **One draw for all of them** (`LanternLayer`, `paper_lantern.gdshader`). The light round each is added to what's behind it. They're drawn in
  real seconds, not on the factory's clock, because the finale is.
- **With Reduced motion** they hang over the whole view, apart from each other, and don't move.
- **The music** is `music.finale`, 28 seconds in the fanfare's D major, a placeholder from `synth_music.py`. It starts with the hands, at 60 beats a
  minute, so every stroke of the tower falls on a beat. The factory's layers fade out for it (`AudioDirector.LayersRest`) and come back
  when it's over. It rings on for 9.5 seconds after the card comes up. Skipping fades it out in a second.
- **Measured** at the cap of 112 golems, with 112 lanterns: 95% of frames take 16.1 to 16.5 ms in four runs of five, and one run with the PC
  busy took 22.5. Without the lanterns it was 16.1 to 17.4, so they cost nothing that can be measured. The far view is close to the limit on its own.

### Step 4 as built (2026-12-17)

- **The finale lasts until the card is closed** (`Finale.ShowsCard`), so the HUD, the roof and the player's hands stay as they were during it.
  It has counted as seen since the card came up: a save made then doesn't play it again.
- **Keep building** is also Escape, Enter, E, or B on a pad. The card takes half a second to come up, and takes no answer until it has. The
  Escape that was held to skip doesn't close it, because it has to be pressed again.
- **A skip lets the lanterns go,** so the card always has them behind it.
- **The numbers** (`FinaleCard`, `SandboxWorld.FinaleFacts`) are counted once a tick, because the windows are counted over the whole city.
- **Watching again starts by day, whatever the hour.** The light and the tower's hands go to noon in 1.2 seconds with the long night's windows
  going out, and the rest plays the same. The tower wears the stage before until the reveal. When the card closes, the light and the hands go
  back to the hour it is by the shorter way, and the windows to what they were. The city's own time (`WorldSky.Ticks`) and the long
  night's end never move, so a save made in the middle keeps nothing of it.
- **With "keep it day" on,** the day comes back over the same 1.2 seconds rather than at once.
- **The Ledger's button** shows on the last plaque once the tower is finished, also in a save from before the finale.

## 8. Decisions (the user's, 2026-12-17)

| | Question | Decision |
|---|---|---|
| 1 | Can the finale move the city's hour on to 8 PM? | **Yes.** At noon, lit windows are pale and lanterns hardly show. The sweep is also what makes the clock the point. |
| 2 | Can the whole city light up for one night, then go back to what the player has lit? | **Yes.** The alternative is the last stage's own 3.5%, which is too little to see. Leaving every window lit for good would leave the later contracts with nothing to light. |
| 3 | What rises over the roofs? | **Lanterns, one for each golem.** They're quiet, they fit the hour, and the number is the player's own. |
| 4 | How is it skipped? | **Hold Escape or B, with a circle that fills** (the user's; a tap of either was recommended). The short stage events keep "any key". |
| 5 | How long is it? | **About 22 seconds,** then the card. The player has worked for hours to see it, and can skip it. |
