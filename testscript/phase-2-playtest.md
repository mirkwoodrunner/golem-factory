# Golem Factory — Phase 2 playtest: the first fifteen minutes

**Runnable** (built 2026-10-19). This judges Phase 2 (`docs/roadmap.md`): the Workbench hint,
grey and red, and hover (`docs/onboarding-feedback-design.md`), and the rewritten chapters 1–4
(`docs/guide-chapters-design.md`).

**Why a separate script.** `testscript/phase-1-playtest.md` judges crates and the pack over the
whole game, and lets the player skip chapters with F9. This one times a **new player** through
chapters 1–4 **without** F9, and a player who has already played can't be new again. Run this one
first with a fresh player if both are still to run; the Phase 1 script's start, keys and report
sections apply here unchanged.

---

## Who and how

1. **A player who has never played Golem Factory.** Not the developer, and not someone who
   watched a session. Tell them only: "Follow the guide. Think aloud if you like."
2. **A fresh game.** Choose **New game** on the title, not "Start at chapter" or Continue, so the
   guide starts at step 1. Playtest mode on (`"playtest": true` in `godot/data/sandbox.json`), so
   the report writes. Slots 1 to 5 are left alone, but **quitting writes over the Autosave**: to keep
   a game that is only there, load it and save it into a slot first. Check Settings too: the volume,
   the UI scale and any changed keys carry over from whoever played last.
3. **No F9 in chapters 1–4.** The report records every kit use; a kit use before chapter 5 voids
   the timing, but the session's notes still count.
4. **One sitting, no loading.** Each launch, and each Continue or Load from the title, starts a new
   report at 0:00. After loading a save from an earlier sitting, its "Chapters 1–4" line reads "not
   timed, an earlier save was loaded", and the run can't count. (Reports from before 2026-12-15 gave a
   time instead; one says 1:25.) Chapter 7 is the first to ask for a load.
5. **Don't help.** If they ask, note the question and the step, and answer only after a full
   minute stuck. Mark that step "helped" in the notes.
6. Stop at the start of chapter 5 (the guide's counter reads `CHAPTER 5`), or carry on with the
   Phase 1 script.

## The timing

The report's step timings already record each step's real seconds (`PlaytestSession`). Phase 2
adds one line at the top: **"Chapters 1–4: mm:ss (target 15:00) · kit used: no"**, from New game
(time on the title isn't counted) to entering `r4-card`.

| Ch. | Budget | Watch |
|---|---|---|
| 1 | 5:00 | `program` (was 8:00): did they follow the glowing card and socket? `work`: did they turn while carrying? |
| 2 | 4:30 | cranking for the Presser, and `pipe`, `depot2`. Played instantly the chapter takes 0:56, so most of any overrun is finding things, not the bench |
| 3 | 3:30 | `presser2` and `coal-order`, its two longest steps: does the player find **I** at the Coal cart for its Rate? `pipes2`, and whether the coker read grey while it waited |
| 4 | 2:00 | `turn` (was 4:30): which golem did R turn? `stall`: did they hover the red golem? |

**Passes when** chapters 1–4 take under 15:00 with no kit use. If it fails, the step timings say
where; a chapter over budget by its cranking alone goes to Phase 3's tuning, not to the guide.

Played instantly, chapters 1–4 take 4:22 of game time, 3:15 of it at the bench (chapter by chapter
1:33, 0:56, 1:46, 0:05; measured 2026-12-15, `ChaptersOneToFourFloorTests`). Three full runs from
this project's own reports, for comparison (who played isn't recorded):

| Run | Total | Ch. 1 | Ch. 2 | Ch. 3 | Ch. 4 |
|---|---|---|---|---|---|
| 2026-11-08 | 17:55 | 4:34 | 7:27 | 3:58 | 1:54 |
| 2026-11-15 | 15:45 | 4:50 | 4:35 | 4:37 | 1:41 |
| 2026-11-21 | 13:23 | 6:00 | 2:19 | 4:23 | 0:40 |

## What to watch

- **The hint.** Did they drag the glowing card to the glowing socket, or hunt in the vault? Did
  they ever think a card had been placed for them? (It never is.)
- **Turning.** Did R ever turn the wrong golem? Did the teal and gold tiles, with their arrows,
  tell them which way the golem faced before they set it down?
- **Grey and red.** A Presser waiting for Scrap is grey; a golem facing nothing is red. Did they
  ever go to fix a grey golem? Ignore a red one?
- **Hover.** Did they hover golems without being told? On a red golem, did the card's fix line
  tell them what to do?
- **The alerts strip.** With only grey golems it reads "No golem needs you · N waiting for
  goods." Did that read as calm, or as a problem?
- **The pack's count.** Taking goods says what the pack now holds ("+12 Scrap · 57/100"). Did they
  notice a pack filling up before "pack full" stopped them?
- **Straining.** A busy golem's "nearly full" is on hover only. Did anything back up without
  them noticing in time?

## The questions

The guide no longer asks these in game (cleared 2026-11-21); ask them after the run, or answer them
in your notes. New in Phase 2:

| Asked at step | Question | Answers |
|---|---|---|
| `depot` | The glowing card and socket: did they show you what to drag? | Clear · Took a moment · In my way |
| `r4-card` | Turning golems with R: how did it go? | Easy · Fiddly · I turned the wrong one |
| `r4-card` | Waiting golems go grey, stuck ones red. Could you tell which needed you? | Always · Mostly · No |
| `r4-card` | Hovering a golem shows its arrows and, when stuck, why. Did you use it? | Often · Once or twice · Didn't know |
| `r4-card` | When the golem stopped red, did its badge and hover tell you what was wrong? (`badge`, reworded) | Clearly · Vaguely · I didn't hover it |
| `expand` | A busy golem's "nearly full" is on hover only. Did you ever miss a warning? | Never · Once (say where) · Often |

Four of them are about the opening of chapter 5.

## Numbers to judge

| Number | Value |
|---|---|
| Hover delay before the card | 0.25 s |
| `Waiting` dwell (tint and badge) | 2 s |
| The hint's pulse | 1.2 s, alpha 0.35 to 0.95 |
| A chapter 1–4 guide text | at most 240 characters |
