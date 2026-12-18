# Golems with character

**Status: approved 2026-12-17.** The user took all five recommendations (§7). All four steps of §6 are built. The mockups are `mock-1-hover.png`,
`mock-2-workbench.png` and `drafts/mock-3-movement.gif` in `public/images/golems/` (kept locally). The first two are real frames with text painted
over by a script. The third moves the golems' own pictures.

## The problem

The five chassis are the best art in the game, and each one looks like somebody. They don't act like anybody.

- **They move in step.** Each golem's breathing and blinking run on a timer that starts when its picture is made. A load makes every
  picture in one frame, so after it every golem that isn't mid-stroke rises, sinks and blinks together.
- **They all wait the same way:** a slow rise and fall, whatever the chassis. A late factory has many golems waiting.
- **They don't notice the player,** who built them by hand and walks past them for hours.
- **They have no history.** A Scavenger from the first ten minutes is the same as one stamped a minute ago. `GolemEntity.CompletedCycles`
  counts cycles, but it isn't saved and no screen shows it.
- **They can't be named.** "Scavenger #4" is all there is.

## The idea in one paragraph

Every golem breathes in its own rhythm, and each chassis has a small habit while it waits. When the player walks up, a golem blinks twice, hops, and
chirps in a voice of its own. Its card says how long it has served and what it has made. The player can give it a name, which is
then its name everywhere. It still follows its program exactly.

## 0. Invariants

1. **Looks and words only.** No tick, rule, cost or order reads a name, a record or a greeting. A golem never waits to finish a hop. The factory makes
   the same goods, tick for tick, with all of this and without it.
2. **A golem that needs the player stands dead still.** Red (stuck) and blue (no steam) have no habit and no greeting. A golem that
   hopped under a red badge would say that nothing is wrong.
3. **A golem is always drawn facing its real way.** Facing decides where goods go, so none turns to look at the player.
4. **Work comes first.** A stroke is driven by the program's progress, and shows when the output will appear. A greeting waits for a gap, or doesn't come.
5. **The number stays.** "#4" is in every place a golem is named, so a search by eye works, and two golems can share a name.
6. **The golem's picture moves as a whole.** No limb is drawn or turned by script.
7. **Reduced motion** stops the habits and the hop. The eyes still blink.
8. **Saves** are append-only. A golem from an older save has no name, and its record starts when the save is first loaded.
9. **The frame budget holds.** It's the one sprite each golem already has, with nothing new per golem in the tree.

## 1. A rhythm and a habit

**Rhythm.** Each golem's breathing and blinking start at a point of its own, from its number, and run up to 10% faster or slower.

**Habits,** every 8 to 20 seconds, while a golem is waiting or has no program:

| Chassis | Habit |
|---|---|
| Scavenger | Leans one way and then the other, as if looking round |
| Brass Presser | Sighs: sinks a little, with a puff of steam from its chimney |
| Aether-Hauler | Rolls back and forth on its treads |
| Mainspring Overclocker | Shivers, like a spring with nothing to drive |
| Zeppelin Freight Loader | Lifts off the floor for a moment, and settles |

Each takes about a second and moves a few pixels, so a waiting golem still reads as waiting. The grey tint and the badge don't change.

## 2. The greeting

When the player comes within a tile and a half, a golem blinks twice, hops, and chirps.

- **Once per visit.** It doesn't greet again for two minutes, or while the player stays near.
- **One at a time.** Walking along a line sends a hello down it, a fifth of a second apart, and not a chorus.
- **A golem mid-stroke** greets if a gap comes within two seconds. Otherwise it only works.
- **The voice** is one short chirp for each chassis, high for a Scavenger and low for a Zeppelin, with the pitch set a little by the golem's number, so
  each one always sounds like itself. It's quiet, on the Effects volume. The sounds are placeholders from `synth_music.py`.
- **It also greets its first program,** when the Workbench closes after the first **ENGAGE GEARS**. That's the moment it comes alive.

## 3. The record

One more line on the hover card, and the same two facts under the picture at the Workbench:

> In service since day 1 · 4,212 Iron Plate made

- **What it says:** the good it has made most of, or "9,310 goods moved" for a golem that only carries. A new golem says "In service since today".
- **Where it's from:** the moment an Assemble finishes, and the units that a Push or a Freight Launch sends off. Both moments exist already.
- **The Overview** gets one line under its totals: "Hardest worker: Rusty #4 · 4,212 goods". Clicking it goes to that golem on the map.
- **A red golem's card leaves the line out.** That card is for the fix.

## 4. The name

Under the picture at the Workbench is a plate with the golem's name. Clicking it types a new one, as with a saved layout's name. A die beside it picks
one from a list of about 60 (Rusty, Bramble, Pip, Cogsworth), which is also how it's done on a pad.

- **The name takes the chassis's place, and the number stays.** "Scavenger #4" becomes "Rusty #4" in the alerts, on the cards, at the bench and on the
  map. The hover card's title is "Rusty #4 · Clockwork Scavenger".
- **12 letters at most.** "Overclocker" has 11, so no line gets longer than it can be today.
- **Clearing it** gives the chassis's name back.
- **The name and the record belong to that golem.** They survive carrying, reprogramming, a save, and undoing the wrecking bar. A stamped copy or a golem from a patent starts
  fresh. A golem that's sold or wrecked takes them with it.
- **A sale says the name:** "Rusty #4 now works for the Tramway Company."

## 5. How it's built

- Core's `Golems/GolemHabits` gives a pose from the chassis, the golem's number and the time, beside `GolemWorkMotion`. `World/GolemGreetings` picks
  who greets, from the player's place. `GolemNode` adds the pose to the one it draws.
- `Golems/GolemRecord` is on the entity and holds the name, the first day and the counts. `GolemNames` stays the only way a golem is named.
- **How it's checked:** Core tests for each invariant, with one that runs a factory twice, with names and greetings and without, and compares it tick for tick.
  A `golem-character` scenario walks past golems, names one by mouse and one by pad, and saves and loads. `perf` is run again at 112 golems.

## 6. Steps

Each one is shown to the user before it's committed. Movement is shown as a short animation, and the voices as sound files.

1. **The rhythm and the habits** (§1). Built 2026-12-17.
2. **The greeting and the voices** (§2). Built 2026-12-17.
3. **The record** (§3). Built 2026-12-17.
4. **The name** (§4). Built 2026-12-17.

**What isn't in it:**

- Personalities that change how a golem works, or golems that like and dislike things. That breaks the rule that golems are rigid.
- Speech bubbles. A badge over a golem means something, and a second kind would hide the first.
- Hats, paint and medals. Each has to be drawn for 28 pictures of every chassis.

### Step 1 as built (2026-12-17)

- **Core's `GolemHabits`** has the rhythm, the habits and when each comes due. They're worked out from the golem's id and the time, so nothing is
  kept or saved, and a golem has the same rhythm after a load.
- **A habit that came due while the golem was busy isn't taken up halfway.** A golem in the player's hands has none.
- **The moves are larger than in the mockup.** At the usual zoom a golem is drawn at half its size, where a pixel or two can't be seen. A habit moves
  one 2 to 7 pixels on the screen, over 1.4 seconds, and the Overclocker's shiver about one.
- **The Hauler rolls the way its treads point,** so toward and away from the player when it faces north or south.
- **Measured:** before this, after a load, every idle golem's eyes lit together for 35 of 482 frames. Now they never do. The frame times at 112
  golems are the same with it and without it.

### Step 2 as built (2026-12-17)

- **Core's `World/GolemGreetings`** says who greets and when, and how the eyes and the hop go. It only reads the factory. A test runs the same
  minute with the player beside a golem and away from it, and compares every tick.
- **A visit** starts when the player comes within 1.5 tiles and ends when they're 3 tiles away, so a step back and forth is one visit. A golem that was
  built, loaded or put down beside the player greets the next time they come.
- **A gap** is a quarter of a second with no stroke. A golem that works without a pause never has one, so it never greets.
- **Its first program:** most golems start work at once, so after half a second without a gap the hello is the chirp alone. One that's stuck
  says nothing.
- **The voices** are from `Tools/Audio/synth_voices.py`, five slots named `voice.*` at −18 dB. Each golem's is up to 2.5 semitones higher or lower.
- **The [E] prompt moved up for golems,** to over the head. It lay across the eyes, which are what greets the player.
- **Nobody greets** while a screen is up, during the finale, or under the workshop's roof.

### Step 3 as built (2026-12-17)

- **`Core/Golems/GolemRecord`** is on every golem: its first day, what it has made by good, and the goods it has moved. `UI/GolemRecordText` has
  the words. A test runs the same minute with empty records and with huge ones, and compares every tick.
- **Nothing counts twice.** A golem that makes goods pushes them too, and those count as made only. A byproduct counts as made.
- **The line says the larger of the two:** the good it has made most of, or the goods it has moved. The hardest worker is the one with the most made
  and moved together.
- **The card of a golem that's out of steam** leaves the line out too, as a red one's does.
- **At the Workbench** the two facts are on two lines under the picture, and they count on while the screen is open.
- **On the Overview** the map is 24 pixels shorter, to make room for the hardest worker under the totals. Until a golem has made or moved
  something, there's no line.
- **An older save** has no records, so each golem's starts on the day the save is first loaded.

### Step 4 as built (2026-12-17)

- **The name is part of the record** (`GolemRecord.Name`), so it's saved and given back by undo the same way, and a stamped copy has none.
  `GolemNames` reads it, so every place that names a golem says it: the alerts, the cards, the [E] prompt, the Workbench, the map and the Overview.
- **The plate** is a text field under the picture with "Name it" in it until there's a name. Enter or a click anywhere else keeps what was
  typed, and Escape takes it back without closing the Workbench. The name is the golem's at once: it isn't part of the program, so it doesn't
  wait for the lever. The chassis line under it ends with the number: "Clockwork Scavenger #5".
- **What can be typed:** what the game's font draws, one space at a time, 12 letters at most, and no "#", because the number after it is
  the golem's own.
- **The die** (`GolemNaming.Names`, 60 names) never gives the name the golem already has. With a pad, the ring stops on the die and A rolls it.
  The ring stays there for another roll, even while the guide points somewhere else.
- **A sale:** a named golem's message is "Rusty #4 now works for the Tramway Company · 2 of 3". One with no name is still "Sold".

## 7. Decisions (the user's, 2026-12-17)

| # | Question | Decision |
|---|---|---|
| 1 | Does the player name golems, or does each come with a name? | **The player names them.** A name then marks a golem that matters to its owner, and an alert about any other still says "Scavenger". A factory of 112 random names says nothing. |
| 2 | Does a golem wave? | **Not yet: it hops and blinks.** A wave needs a new picture for every chassis in every direction, 20 in all, which you'd have to render. The greeting is built so that those pictures can be added. |
| 3 | Do greetings have a voice? | **Yes,** quiet, and one at a time. You'd judge the sounds. |
| 4 | Which golems have habits? | **Only those waiting or with no program.** Working golems already move, and stopped ones must stay still. |
| 5 | Does the Overview name the hardest worker? | **Yes.** It's one line, and it gives the record somewhere to matter. |
