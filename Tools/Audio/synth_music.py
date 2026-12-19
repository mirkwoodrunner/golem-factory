"""The music: the pieces (music_pieces.py), the Clock Tower fanfare, the tower's bell and the finale
(docs/audio-design.md §4, docs/music-design.md).

The pieces are numpy and MP3 through PyAV, so this runs on a Python that has both, as ComfyUI's embedded one does
(build_cc0.py needs the same). The fanfare, the bell and the finale reuse synth_samples' building blocks, in D, so
they belong to the same music as the pieces.

    <python with PyAV and numpy> Tools/Audio/synth_music.py [out_dir]     # default godot/audio/
"""
import os
import sys

sys.path.insert(0, os.path.dirname(__file__))
from music_pieces import write_pieces  # noqa: E402
from synth_samples import RATE, at, mix, scale, tone, write_wav  # noqa: E402

MUSIC_BOX = ((1, 1.0), (3, 0.25), (5.2, 0.08))
CELESTA = ((1, 1.0), (2, 0.35), (4.1, 0.1))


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
    write_pieces(out_dir)
    write_wav(os.path.join(out_dir, "music.tower-fanfare.wav"), normalized(fanfare()))
    write_wav(os.path.join(out_dir, "amb.tower-bell.wav"), normalized(tower_bell()))
    write_wav(os.path.join(out_dir, "amb.tower-stroke.wav"), normalized(tower_stroke()))
    write_wav(os.path.join(out_dir, "music.finale.wav"), normalized(finale()))
    print(f"wrote the pieces, the fanfare, the tower's bell and its stroke, and the finale to {out_dir}")


if __name__ == "__main__":
    main()
