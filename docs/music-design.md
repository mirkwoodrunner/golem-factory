# Longer music

**Status: decided 2026-12-18. The user approved the sample and took every recommendation in §7. All three steps are built (§6).** The listening sample is `public/audio/music/workshop-full.m4a`, with
`workshop-layer1.m4a` beside it (kept locally). It's one draft piece, "The Workshop", made by script in today's instruments: 2 minutes 16 seconds in
seven sections. The first file has all four layers, and the second has the first layer alone, as a small factory hears it.

## The problem

- **The music is one 10.7-second loop:** four layers of four bars in D minor at 90 beats a minute (`audio-design.md` §2). A two-hour session, as in
  `testscript/endless-soak.md`, hears it about 670 times.
- **It stops changing early.** The layers come in at 1, 4, 16 and 48 golems. After that, nothing in the music moves, however far the factory gets.
- **It doesn't know where the game is.** The fanfare, the tower's bell and the finale do, but the music sounds the same in the first chapter
  and after the tower, at noon and at midnight.
- **It never rests.** Music that plays without a break for hours stops being heard, or starts to tire.

## The idea in one paragraph

The music becomes pieces instead of a loop. Each piece lasts about two and a half minutes, has sections that go somewhere and come back, and
ends. Between pieces the player hears the factory for a minute or two. Every piece uses today's instruments and keeps today's four layers, so the
music still grows with the factory. More pieces join as the Clock Tower rises, and the night has a quieter piece of its own. After the finale,
the tower's tune comes back as a piece.

## 0. Invariants

1. **Sound only.** No rule reads which piece plays. The factory makes the same goods, tick for tick, with music and without it.
2. **Every piece is a slot** (`audio-design.md` §0.1). The data names its four layer files, and a final piece replaces a placeholder with no code
   change.
3. **The layers keep their rule** (`audio-design.md` §4). They come in with the factory's size, and one wrecked golem doesn't take a layer
   away. Every layer of a piece has the same length, key and tempo, so any set of them sounds finished.
4. **Music runs on the wall clock, not the factory's.** It doesn't speed up at 4x, and it keeps playing while the game is paused
   (`audio-design.md` §0.3).
5. **The big moments keep their own sound.** The fanfare still ducks the music, and the finale still has the music to itself.
6. **The Music slider and the mute cover every piece.** The pause between pieces is silence on the Music bus only: the factory's sounds go on.
7. **Tests and scenarios are silent** (`audio-design.md` §0.6). Which piece plays and when is Core's, so a test can follow it.
8. **The frame budget holds.** The music streams from one player, with nothing new per frame.

## 1. The pieces

- **About two and a half minutes each,** in sections: a quiet opening, a theme, a middle that moves somewhere else, the theme again changed, and
  an ending that lets the last chord ring. The sample has seven: an opening, the theme, a brighter middle in F major, and the theme answered.
  Then come a darker bridge, the theme with a high answer, and the ending.
- **Today's instruments and layers:** 1 is the pad and the music box, 2 the bass, 3 the clockwork ticks, and 4 the celesta's tune. Each piece has
  its own key and tempo, near D minor and 90, so the fanfare and the finale still belong to the same music.
- **How many** is decision 5. The recommendation is six: four for the day, one for the night and the tower's piece. That's about 15
  minutes of music, against 11 seconds today.

## 2. When pieces play

- **One after another, with a rest between them** (decision 2). After a piece ends, the factory is heard alone for 60 to 150 seconds,
  a different length each time, and then the next piece starts.
- **The order is shuffled:** every piece that has joined plays once before any plays again, and never the same piece twice in a row.
- **A new game or a load** starts a piece within two seconds, so the first minute isn't silent. The title screen plays the first piece.
  A load goes into the running world, so a piece already playing, such as the title's, plays on, and a rest ends at once.
- **Pieces join as the tower rises** (decision 3). "The Workshop" and the night's piece play from the start. Another day piece joins with
  each of the tower's first three stages, and the tower's piece joins after the finale and plays first after it. Creative has every piece from
  the start. A piece that has joined since the last choice plays next, day or night; until the finale has played, the music counts
  the tower's stages before the last, so the tower's piece is new after it even when the finale waited for a screen.
- **The night** (decision 4): while the street's lamps are lit (`DayCycle.LampsLitAt`), the next piece comes from the night's pieces. A
  piece that's playing when the lamps come on plays to its end. With "Day and night" turned off, it's always day.

## 3. The layers inside a piece

- A piece starts with as many layers as the factory has then, and they still come and go over 4 seconds while it plays.
- During a rest no layer plays. The layer count is still kept, so the next piece starts with the right number.

## 4. The moments

- **The fanfare** ducks a piece as it ducks today's loop. In a rest, it plays on its own.
- **The finale** fades the piece out over 2 seconds and has the music to itself. A rest follows, and then the tower's piece.
- **The tower's bell** at 8 is ambience, and it plays over a piece or a rest.

## 5. How it's built

- **Core's `Audio/MusicPlan`**, owned by `AudioDirector`, chooses the next piece and how long a rest lasts, from the tower's stages, the hour
  and a random number seeded per session. It counts wall-clock seconds, not ticks. Tests can follow every choice without the engine.
- **One player streams the piece.** Each piece is Godot's `AudioStreamSynchronized` of its four layer files, which keeps them in step to the
  sample and sets each layer's volume as it plays. Both this class and `AudioStreamInteractive` are in the C# bindings of this Godot build.
  Step 1 checks that the volumes change while a piece plays.
- **The files are MP3, not WAV.** A minute of one layer as WAV is 5.3 MB, so 15 minutes in four layers would be about 320 MB. As MP3 at 64 kbit/s
  mono it's about 29 MB, against 36 MB for the whole repository today. MP3 is the format this machine can make: the Python that builds the
  effects (`build_cc0.py`) has an MP3 encoder but no good OGG one. Every layer of a piece passes through the same encoder, so they stay in step.
  A piece is encoded again only when it changes, because each new version adds its size to git's history.
- **The script:** `Tools/Audio/synth_music.py` writes the pieces with numpy, which the effects' Python already has. The sample took 8 seconds,
  where pure Python ran for more than 10 minutes without finishing. `verify_audio.py` learns to read MP3 and checks that a piece's layers have equal lengths, that it ends in
  silence, and that its peaks stay at or under −1 dBFS.
- **How it's checked:** Core tests for the plan (the order, the rests, which pieces have joined, the night, the fanfare and the finale), the
  `audio` scenario through a piece, a rest and the next piece, and `perf` at 112 golems.

## 6. Steps

Each one is shown to the user before it's committed. The music is sent as sound files.

1. **The player and the plan,** with "The Workshop" as the only piece, and the rests between plays. Today's loop and its four slots go.
   **Built 2026-12-18:** `Core/Audio/MusicPlan`, the `music.workshop` slot (`layers` in `audio.json`), `AudioNode`'s
   one player, `Tools/Audio/music_pieces.py`, and `verify_audio.py` on MP3. The piece is 4.4 MB in four layers. The
   `audio` scenario confirmed that a layer's volume reaches the mix while the piece plays. The fanfare doesn't duck
   the music, and never did: §2 of `audio-design.md` says it does, but nothing was built. That's left as it was.
2. **The day's pieces** and their joining with the tower's stages.
   **Built 2026-12-19:** "The Belt Line" (`music.belts`, A minor at 100, 2:03), "The Steam Waltz" (`music.waltz`,
   F major in three at 108, 1:53) and "Aether Lamps" (`music.lamps`, E minor at 96, 2:08), joining at the tower's
   stages 1, 2 and 3 (`joinsAtStage` in `audio.json`). `music_pieces.py` now writes every piece through one `Piece`
   engine; "The Workshop" comes out sample for sample as before. A piece that joins mid-round plays before any piece
   repeats, so a new stage's piece is usually the next one heard. The four day pieces are 8 minutes 20 seconds, and
   their files about 16 MB: shorter than §1's two and a half minutes each. The listening files are
   `public/audio/music/belt-line-full.m4a`, `steam-waltz-full.m4a` and `aether-lamps-full.m4a` (kept locally).
3. **The night's piece and the tower's piece.**
   **Built 2026-12-19:** "Lamplight" (`music.night`, G minor at 66, 2:07): the music box in quarters, the bass on one
   and three, the ticks and the tune soft. It's marked `night` in `audio.json`, and the plan reads the world's
   `Sky.LampsLit`, which "Day and night" off keeps false. "The Clock Tower" (`music.tower`, D major at 84, 2:26): the
   finale's lantern tune as its theme, each time ending on the fanfare's four notes going up; `joinsAtStage` 4. The
   `finale` scenario hears it first after the finale's rest at 8 PM. The six pieces are 12 minutes 52 seconds, their
   files about 24 MB. The listening files are `public/audio/music/lamplight-full.m4a` and `clock-tower-full.m4a`.

**What isn't in it:**

- Music that follows what happens moment to moment, such as stalls, alerts or the player's place. The red stall already has its chime, and
  music that turned tense with every stall would make the factory feel broken.
- A piece for each chassis or each part of the map. Today there are no places to tell apart by ear.
- A music player in the menus.

## 7. Decisions (yours)

**Decided 2026-12-18: the recommendation on all five.** The script makes the pieces, with rests of 60 to 150 seconds. Pieces join with the
tower's stages, the night has one quieter piece, and there are six pieces in all.

| # | Question | Recommendation | The other way |
|---|---|---|---|
| 1 | Where do the pieces come from? | **The script, as today's music is,** in today's instruments, written as in the sample. It keeps the layers, the key of the fanfare and the finale, and no licence to track. It will still sound plain. | Pieces made with an AI music model in ComfyUI (for example ACE-Step), which you'd run. They'd sound richer, but each comes as one finished mix, not four layers, so the music would no longer grow with the factory, and each needs a listen and its licence recorded. |
| 2 | Rests between pieces? | **Yes, 60 to 150 seconds of the factory alone.** The music comes back as something heard again. | Music without a break, piece after piece. |
| 3 | How do pieces join? | **With the tower's stages:** one day piece at first, one more with each of the first three stages, and the tower's piece after the finale. A new piece then marks how far the factory has come. | Every piece from the start. |
| 4 | Does the night have its own music? | **Yes, one quieter piece:** the music box and the pad, slower, with the ticks soft. | The same pieces at any hour. |
| 5 | How much music? | **Six pieces, about 15 minutes, about 29 MB.** | Fewer pieces to keep the repository small, or more for longer sessions, at about 2 MB a minute. |
