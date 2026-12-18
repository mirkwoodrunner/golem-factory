"""The music: four stacking layers, the Clock Tower fanfare, the tower's bell and the finale (docs/audio-design.md §4, decision 2).

One key (D minor), one tempo (90 bpm), one length (4 bars, 10.67 s), so the layers loop together
and any set of them sounds finished. Layer 1 always plays; the others fade in as the factory
grows (AudioRules.MusicLayers). Standard library only, reusing synth_samples' building blocks.

    python Tools/Audio/synth_music.py [out_dir]     # default godot/audio/
"""
import math
import os
import random
import sys

sys.path.insert(0, os.path.dirname(__file__))
from synth_samples import (RATE, at, bandpass, envelope, apply, mix, noise, scale,  # noqa: E402
                           tone, write_wav)

BEAT = 60 / 90
BAR = BEAT * 4
LENGTH = BAR * 4

# Dm, Bb, F, C: a falling, unhurried loop.
CHORDS = [
    (146.83, 174.61, 220.00),
    (116.54, 146.83, 174.61),
    (130.81, 174.61, 220.00),
    (130.81, 164.81, 196.00),
]
ROOTS = [73.42, 58.27, 87.31, 65.41]
ARPS = [
    (587.33, 698.46, 880.00, 698.46),
    (466.16, 587.33, 698.46, 587.33),
    (523.25, 698.46, 880.00, 698.46),
    (523.25, 659.25, 783.99, 659.25),
]
# The counter-melody: one long note or two per bar, high and sparse.
MELODY = [
    [(0, 2, 1174.66), (2, 2, 1046.50)],
    [(0, 3, 932.33), (3, 1, 880.00)],
    [(0, 2, 880.00), (2, 2, 1046.50)],
    [(0, 4, 987.77)],
]

MUSIC_BOX = ((1, 1.0), (3, 0.25), (5.2, 0.08))
CELESTA = ((1, 1.0), (2, 0.35), (4.1, 0.1))


def wrap(track):
    """Folds anything past the loop's end back onto its start, so a tail rings across the seam."""
    n = int(RATE * LENGTH)
    out = track[:n] + [0.0] * max(0, n - len(track))
    for i, v in enumerate(track[n:]):
        out[i % n] += v
    return out


def place(note, start):
    """A note at `start` seconds in a buffer the loop's length plus a tail, for wrap()."""
    return at(note, start, LENGTH + 3.0)


def layer1():
    """The pad and the music-box arpeggio: calm on its own."""
    tracks = []
    for bar, (chord, arp) in enumerate(zip(CHORDS, ARPS)):
        start = bar * BAR
        for f in chord:
            pad = tone(f, BAR + 1.0, attack=0.5, decay=1.8, partials=((1, 1.0), (2, 0.2)), detune=0.002)
            tracks.append(place(scale(pad, 0.10), start))
        for step in range(8):
            note = tone(arp[step % 4], BEAT * 1.5, attack=0.002, decay=0.3, partials=MUSIC_BOX)
            tracks.append(place(scale(note, 0.14), start + step * BEAT / 2))
    return wrap(mix(*tracks))


def layer2():
    """A soft plucked bass on the downbeats: the factory has a pulse."""
    tracks = []
    for bar, root in enumerate(ROOTS):
        for beat, mult in ((0, 1.0), (2, 1.5), (3, 1.0)):
            note = tone(root * mult, BEAT * 1.5, attack=0.004, decay=0.35, partials=((1, 1.0), (2, 0.5), (3, 0.15)))
            tracks.append(place(scale(note, 0.30 if beat == 0 else 0.2), bar * BAR + beat * BEAT))
    return wrap(mix(*tracks))


def layer3(rng):
    """Clockwork percussion: a wooden tick on every beat, a lighter tock off it, a ratchet per bar."""
    tracks = []
    tick_len = 0.08
    for bar in range(4):
        for beat in range(4):
            t0 = bar * BAR + beat * BEAT
            n = int(RATE * tick_len)
            tick = mix(tone(1800, tick_len, attack=0.0005, decay=0.012, partials=((1, 1.0), (2.4, 0.3))),
                       apply(bandpass(noise(tick_len, rng), 2000, 7000), envelope(n, 0.0005, 0.006)))
            tracks.append(place(scale(tick, 0.16), t0))
            tock = tone(1200, tick_len, attack=0.0005, decay=0.01, partials=((1, 1.0), (2.7, 0.2)))
            tracks.append(place(scale(tock, 0.07), t0 + BEAT / 2))
        # A little ratchet on the last beat of the bar: four quick clicks.
        for k in range(4):
            n = int(RATE * 0.03)
            click = apply(bandpass(noise(0.03, rng), 3000, 9000), envelope(n, 0.0003, 0.004))
            tracks.append(place(scale(click, 0.06), bar * BAR + 3.5 * BEAT + k * BEAT / 8))
    return wrap(mix(*tracks))


def layer4():
    """The counter-melody on a celesta: the big factory sings."""
    tracks = []
    for bar, notes in enumerate(MELODY):
        for beat, beats, f in notes:
            note = tone(f, beats * BEAT + 1.0, attack=0.01, decay=0.9, partials=CELESTA, detune=0.001)
            tracks.append(place(scale(note, 0.11), bar * BAR + beat * BEAT))
    return wrap(mix(*tracks))


BELL = ((1, 1.0), (2.0, 0.4), (2.76, 0.25), (5.4, 0.1))


def fanfare():
    """A Clock Tower stage: a rising D-major arpeggio on bells, then a held chord. About 3.5 s."""
    tracks = []
    for k, f in enumerate((293.66, 369.99, 440.00, 587.33)):
        tracks.append(at(scale(tone(f, 2.5, attack=0.003, decay=0.6, partials=BELL), 0.25), k * 0.16, 4.0))
    for f in (293.66, 369.99, 440.00, 587.33, 739.99):
        held = tone(f, 3.2, attack=0.02, decay=1.4, partials=((1, 1.0), (2, 0.3), (3, 0.12)), detune=0.002)
        tracks.append(at(scale(held, 0.12), 0.7, 4.0))
    return mix(*tracks)


def tower_bell():
    """The finished tower at 8: the fanfare's bell, low, struck twice. A and then D, so it sits in the music's key."""
    strokes = [at(scale(tone(f, 4.0, attack=0.004, decay=1.1, partials=BELL, detune=0.001), 0.5), start, 5.4)
               for f, start in ((220.00, 0.0), (146.83, 1.3))]
    return mix(*strokes)


def tower_stroke():
    """One stroke of the tower's bell for the finale's eight: its D, struck harder, with longer to ring."""
    return at(scale(tone(146.83, 5.0, attack=0.003, decay=1.5, partials=BELL, detune=0.001), 0.5), 0.0, 5.0)


def finale():
    """The finale, about 28 s in the fanfare's D major. Sixty beats a minute, so the tower's strokes, from its fifth
    second, are on the beat. The hands sweep over a swell; each stroke brings a note more; then the fanfare's four
    notes, slow and from the top, as the lanterns rise."""
    end = 28.0
    tracks = []

    def put(note, level, start):
        tracks.append(at(scale(note, level), start, end))

    def pad(chord, start, seconds, level, attack=1.2):
        for f in chord:
            put(tone(f, seconds + 1.5, attack=attack, decay=seconds, partials=((1, 1.0), (2, 0.25), (3, 0.06)), detune=0.002), level, start)

    def box(f, start, level=0.13, decay=0.7):
        put(tone(f, 2.5, attack=0.003, decay=decay, partials=MUSIC_BOX), level, start)

    def sing(f, start, beats, level=0.17):
        put(tone(f, beats + 1.6, attack=0.02, decay=1.2, partials=CELESTA, detune=0.001), level, start)

    d3, fs3, g3, a3, b3 = 146.83, 185.00, 196.00, 220.00, 246.94
    cs4, d4, e4, fs4, g4, a4, b4 = (x * 2 for x in (138.59, d3, 164.81, fs3, g3, a3, b3))

    # 0 to 4: the hands go round.
    pad((d3 / 2, a3 / 2, d3), 0.0, 4.0, 0.13, attack=3.0)
    for start, f in ((1.0, a3), (2.0, b3), (3.0, cs4), (3.5, e4)):
        box(f * 2, start, 0.09)

    # 4 to 12: eight strokes, a note more in the figure with each.
    for k, chord in enumerate(((d3, fs3, a3), (b3 / 2, d3, fs3), (g3 / 2, b3 / 2, d3), (a3 / 2, d3, e4 / 2))):
        pad(chord, 4.0 + k * 2, 2.0, 0.11, attack=0.4)
        figure = [f * 2 for f in chord] + [chord[0] * 4, chord[1] * 4]
        for beat in range(2):
            notes = 1 + (k * 2 + beat) // 2 + beat % 2
            for n in range(min(notes, len(figure))):
                box(figure[n] * 2, 4.0 + k * 2 + beat + n / max(notes, 2), 0.07 + 0.008 * k)
    for start, beats, f in ((4.0, 2, d4), (6.0, 2, fs4), (8.0, 2, a4), (10.0, 1, b4), (11.0, 1, cs4 * 2)):
        sing(f, start, beats, 0.13)

    # 12 to 24: the lanterns.
    for start, seconds, root, chord in (
            (12.0, 3.0, d3 / 2, (d3, fs3, a3, d4)), (15.0, 1.5, g3 / 2, (d3, g3, b3)), (16.5, 1.5, a3 / 2, (e4 / 2, a3, cs4)),
            (18.0, 1.5, b3 / 2, (d3, fs3, b3)), (19.5, 1.5, g3 / 2, (d3, g3, b3)), (21.0, 1.5, a3 / 2, (d3, e4 / 2, a3)),
            (22.5, 4.0, d3 / 2, (d3, fs3, a3, d4))):
        pad(chord, start, seconds, 0.10, attack=0.5)
        put(tone(root, seconds + 1.2, attack=0.05, decay=seconds * 0.8, partials=((1, 1.0), (2, 0.4), (3, 0.1))), 0.20, start)
        figure = [f * 2 for f in chord] + [chord[0] * 4]
        for n in range(int(seconds * 2)):
            box(figure[n % len(figure)] * 2, start + n / 2, 0.07)
    for start, beats, f in (
            (12.0, 1, d4 * 2), (13.0, 1, a4), (14.0, 1, fs4), (15.0, 1, b4), (16.0, 0.5, a4), (16.5, 1.5, e4),
            (18.0, 1, fs4), (19.0, 0.5, a4), (19.5, 1, d4 * 2), (20.5, 0.5, b4), (21.0, 1, a4), (22.0, 0.5, e4),
            (22.5, 1, d4), (23.5, 0.5, fs4), (24.0, 0.5, a4), (24.5, 3, d4 * 2)):
        sing(f, start, beats)

    x = mix(*tracks)
    fade = int(RATE * 2.0)  # whatever still rings goes out with it
    return [v * min(1.0, (len(x) - i) / fade) for i, v in enumerate(x)]


def normalized(x, peak_db=-3.0):
    return scale(x, 10 ** (peak_db / 20))


def main():
    out_dir = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(__file__), "..", "..", "godot", "audio")
    os.makedirs(out_dir, exist_ok=True)
    rng = random.Random("music")
    layers = [layer1(), layer2(), layer3(rng), layer4()]
    # One gain for all four, set by their sum, so the stack never clips and the balance holds.
    total = mix(*layers)
    gain = 10 ** (-3.0 / 20) / (max(abs(v) for v in total) or 1.0)
    for i, layer in enumerate(layers, start=1):
        write_wav(os.path.join(out_dir, f"music.layer.{i}.wav"), [v * gain for v in layer])
    write_wav(os.path.join(out_dir, "music.tower-fanfare.wav"), normalized(fanfare()))
    write_wav(os.path.join(out_dir, "amb.tower-bell.wav"), normalized(tower_bell()))
    write_wav(os.path.join(out_dir, "amb.tower-stroke.wav"), normalized(tower_stroke()))
    write_wav(os.path.join(out_dir, "music.finale.wav"), normalized(finale()))
    print(f"wrote 4 layers, the fanfare, the tower's bell and its stroke, and the finale to {out_dir}")


if __name__ == "__main__":
    main()
