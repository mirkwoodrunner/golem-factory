"""The pieces of music (docs/music-design.md §1), in numpy: each one about two minutes or more, in sections, in four layers
that play in step. synth_music.py writes them; this module makes the samples and encodes the files.

Each piece's layers share one gain, set by their sum, so any set of them stays under the peak, and one fade at the end,
so every layer ends in silence. Every layer is the same number of samples and goes through the same encoder.
"""
import math
import os
import random

import numpy as np

RATE = 44100
BIT_RATE = 64000  # mono MP3 (docs/music-design.md §5)

MUSIC_BOX = ((1, 1.0), (3, 0.25), (5.2, 0.08))
CELESTA = ((1, 1.0), (2, 0.35), (4.1, 0.1))
PAD = ((1, 1.0), (2, 0.2))
PLUCK = ((1, 1.0), (2, 0.5), (3, 0.15))

NAMES = {'C': -9, 'C#': -8, 'Db': -8, 'D': -7, 'D#': -6, 'Eb': -6, 'E': -5, 'F': -4, 'F#': -3, 'Gb': -3, 'G': -2,
         'G#': -1, 'Ab': -1, 'A': 0, 'A#': 1, 'Bb': 1, 'B': 2}


def freq(note):
    """'A4' is 440 Hz."""
    name, octave = note[:-1], int(note[-1])
    return 440.0 * 2 ** ((NAMES[name] + 12 * (octave - 4)) / 12)


# --- Building blocks: synth_samples' helpers, as arrays ---------------------------------------------------------------

def envelope(n, attack, decay):
    a = max(1, int(RATE * attack))
    i = np.arange(n)
    return np.where(i < a, i / a, np.exp(-(i - a) / (RATE * decay)))


def tone(f, seconds, attack=0.005, decay=0.3, partials=((1, 1.0),), detune=0.0):
    n = int(RATE * seconds)
    t = np.arange(n) / RATE
    v = sum(amp * np.sin(2 * math.pi * f * mult * (1 + detune * k) * t) for k, (mult, amp) in enumerate(partials))
    return v * envelope(n, attack, decay)


def noise(seconds, rng):
    return np.array([rng.uniform(-1.0, 1.0) for _ in range(int(RATE * seconds))])


def _lowpass(x, cutoff):
    k = 1 - math.exp(-2 * math.pi * cutoff / RATE)
    y, out = 0.0, np.empty_like(x)
    for i, v in enumerate(x):
        y += k * (v - y)
        out[i] = y
    return out


def bandpass(x, low, high):
    return _lowpass(x - _lowpass(x, low), high)


def scale(x, peak):
    m = np.max(np.abs(x)) or 1.0
    return x * peak / m


def mix(*tracks):
    out = np.zeros(max(len(t) for t in tracks))
    for t in tracks:
        out[:len(t)] += t
    return out


class Track:
    """One layer's samples, with notes put in at a time."""

    def __init__(self, seconds):
        self.x = np.zeros(int(RATE * seconds))

    def put(self, note, level, start):
        s = int(RATE * start)
        note = scale(note, level)[: len(self.x) - s]
        self.x[s:s + len(note)] += note


# --- The Workshop -----------------------------------------------------------------------------------------------------
# The game's first piece: D minor at 90 beats a minute, today's instruments. Intro 4 bars, A 8, B 8 (F major), A' 8,
# C 8 (the bridge), A'' 8, outro 4, and a held chord. About 2 minutes 16 seconds.

class Workshop:
    BEAT = 60 / 90
    BAR = BEAT * 4
    CH = {  # chord: pad voicing, bass root, arpeggio
        'Dm': (('D3', 'F3', 'A3'), 'D2', ('D5', 'F5', 'A5', 'F5')),
        'Bb': (('Bb2', 'D3', 'F3'), 'Bb1', ('Bb4', 'D5', 'F5', 'D5')),
        'F': (('C3', 'F3', 'A3'), 'F2', ('C5', 'F5', 'A5', 'F5')),
        'C': (('C3', 'E3', 'G3'), 'C2', ('C5', 'E5', 'G5', 'E5')),
        'Gm': (('D3', 'G3', 'Bb3'), 'G1', ('D5', 'G5', 'Bb5', 'G5')),
        'A': (('C#3', 'E3', 'A3'), 'A1', ('C#5', 'E5', 'A5', 'E5')),
    }
    A_CH = ['Dm', 'Bb', 'F', 'C', 'Dm', 'Bb', 'Gm', 'A']
    A_MEL = [[(0, 1.5, 'A5'), (1.5, .5, 'F5'), (2, 2, 'D5')], [(0, 1.5, 'F5'), (1.5, .5, 'D5'), (2, 2, 'Bb4')],
             [(0, 1, 'C5'), (1, 1, 'F5'), (2, 1.5, 'A5'), (3.5, .5, 'G5')], [(0, 2, 'G5'), (2, 2, 'E5')],
             [(0, 1.5, 'A5'), (1.5, .5, 'F5'), (2, 2, 'D6')], [(0, 1, 'D6'), (1, 1, 'C6'), (2, 2, 'Bb5')],
             [(0, 1, 'Bb5'), (1, 1, 'A5'), (2, 2, 'G5')], [(0, 2, 'E5'), (2, 1, 'C#5'), (3, 1, 'E5')]]
    B_CH = ['F', 'C', 'Dm', 'Bb', 'F', 'C', 'Bb', 'C']
    B_MEL = [[(0, 3, 'C6'), (3, 1, 'A5')], [(0, 2, 'G5'), (2, 1, 'E5'), (3, 1, 'G5')], [(0, 2, 'F5'), (2, 2, 'A5')],
             [(0, 3, 'F5'), (3, 1, 'D5')], [(0, 1, 'A5'), (1, 2, 'C6'), (3, 1, 'A5')],
             [(0, 1.5, 'G5'), (1.5, .5, 'A5'), (2, 1, 'G5'), (3, 1, 'E5')],
             [(0, 1, 'D5'), (1, 1, 'F5'), (2, 2, 'Bb5')], [(0, 2, 'C6'), (2, 1, 'G5'), (3, 1, 'E5')]]
    C_CH = ['Gm', 'Dm', 'Bb', 'A', 'Gm', 'Dm', 'Bb', 'A']
    C_MEL = [[(0, 4, 'G5')], [(0, 4, 'F5')], [(0, 2, 'D5'), (2, 2, 'F5')], [(0, 2, 'E5'), (2, 2, 'C#5')],
             [(0, 4, 'Bb5')], [(0, 4, 'A5')], [(0, 2, 'G5'), (2, 2, 'F5')], [(0, 4, 'E5')]]
    # A' answers the tune a third lower in places, as if a second golem joined in.
    A2_MEL = [list(bar) for bar in A_MEL]
    A2_MEL[4] = [(0, 1.5, 'F5'), (1.5, .5, 'D5'), (2, 2, 'A5')]
    A2_MEL[5] = [(0, 1, 'Bb5'), (1, 1, 'A5'), (2, 2, 'F5')]
    INTRO = ['Dm', 'Bb', 'F', 'A']
    OUTRO = ['Dm', 'Bb', 'Gm', 'A']
    SECTIONS = [('intro', INTRO, None), ('A', A_CH, A_MEL), ('B', B_CH, B_MEL), ("A'", A_CH, A2_MEL),
                ('C', C_CH, C_MEL), ("A''", A_CH, A_MEL), ('outro', OUTRO, None)]
    BARS = sum(len(c) for _, c, _ in SECTIONS) + 2  # and the held chord
    LENGTH = BARS * BAR + 3.0

    def bars(self):
        b = 0
        for name, chords, mel in self.SECTIONS:
            for i, c in enumerate(chords):
                yield name, b, c, (mel[i] if mel else None), i, len(chords)
                b += 1

    def layer1(self):
        """The pad and the music box: the piece on its own, as a small factory hears it."""
        BAR, BEAT = self.BAR, self.BEAT
        t = Track(self.LENGTH)
        for name, b, c, _, i, n in self.bars():
            pad, _, arp = self.CH[c]
            for v in pad:
                t.put(tone(freq(v), BAR + 1.0, attack=0.5, decay=1.8, partials=PAD, detune=0.002), 0.10, b * BAR)
            # sparse in the intro, thinning in the outro, eighths elsewhere; in B a note higher
            steps = 4 if name == 'intro' else (8 - 2 * i if name == 'outro' else 8)
            for s in range(steps):
                note = arp[s % 4]
                if name == 'B' and s % 4 == 2:
                    note = note[:-1] + str(int(note[-1]) + 1)
                t.put(tone(freq(note), BEAT * 1.5, attack=0.002, decay=0.3, partials=MUSIC_BOX),
                      0.12 if name != 'C' else 0.09, b * BAR + s * (BAR / steps))
        end = (self.BARS - 2) * BAR
        for v in ('D3', 'F3', 'A3', 'D4'):
            t.put(tone(freq(v), 2 * BAR + 2, attack=0.6, decay=3.5, partials=PAD, detune=0.002), 0.10, end)
        t.put(tone(freq('D5'), 4.0, attack=0.002, decay=1.6, partials=MUSIC_BOX), 0.14, end)
        return t.x

    def layer2(self):
        """The plucked bass: the factory has a pulse."""
        BAR, BEAT = self.BAR, self.BEAT
        t = Track(self.LENGTH)
        for name, b, c, _, i, n in self.bars():
            if name == 'intro':
                continue
            root = freq(self.CH[c][1])
            pattern = ((0, 1.0), (2, 1.5), (3, 1.0)) if name not in ('C', 'outro') else ((0, 1.0), (2, 1.0))
            for beat, mult in pattern:
                t.put(tone(root * mult, BEAT * 1.5, attack=0.004, decay=0.35, partials=PLUCK),
                      0.30 if beat == 0 else 0.2, b * BAR + beat * BEAT)
        t.put(tone(freq('D2'), 2 * BAR, attack=0.004, decay=2.0, partials=PLUCK), 0.3, (self.BARS - 2) * BAR)
        return t.x

    def layer3(self, rng):
        """The clockwork: a tick on the beat, a tock off it, and a ratchet at a section's end."""
        BAR, BEAT = self.BAR, self.BEAT
        t = Track(self.LENGTH)
        for name, b, c, _, i, n in self.bars():
            if name in ('intro', 'outro'):
                continue
            for beat in range(4):
                t0 = b * BAR + beat * BEAT
                L = 0.08
                k = int(RATE * L)
                if name != 'B':  # B is lighter: the tocks only
                    tick = mix(tone(1800, L, attack=0.0005, decay=0.012, partials=((1, 1.0), (2.4, 0.3))),
                               bandpass(noise(L, rng), 2000, 7000) * envelope(k, 0.0005, 0.006))
                    t.put(tick, 0.16, t0)
                t.put(tone(1200, L, attack=0.0005, decay=0.01, partials=((1, 1.0), (2.7, 0.2))), 0.07, t0 + BEAT / 2)
            if i == n - 1 or name == 'C':  # every bar of the bridge, too
                for k2 in range(4):
                    m = int(RATE * 0.03)
                    t.put(bandpass(noise(0.03, rng), 3000, 9000) * envelope(m, 0.0003, 0.004), 0.06,
                          b * BAR + 3.5 * BEAT + k2 * BEAT / 8)
        return t.x

    def layer4(self):
        """The celesta's tune: the big factory sings."""
        BAR, BEAT = self.BAR, self.BEAT
        t = Track(self.LENGTH)
        for name, b, c, mel, i, n in self.bars():
            if not mel:
                continue
            for beat, beats, note in mel:
                level = 0.11 if name != 'C' else 0.09
                t.put(tone(freq(note), beats * BEAT + 1.0, attack=0.01, decay=0.9, partials=CELESTA, detune=0.001),
                      level, b * BAR + beat * BEAT)
                if name == "A''" and beats >= 2:  # the return, with a high answer
                    t.put(tone(freq(note) * 2, beats * BEAT, attack=0.01, decay=0.7, partials=CELESTA), 0.04,
                          b * BAR + (beat + 1) * BEAT)
        return t.x

    def layers(self):
        rng = random.Random('workshop')
        return [self.layer1(), self.layer2(), self.layer3(rng), self.layer4()]


PIECES = {'music.workshop': Workshop}


# --- Finishing and encoding -------------------------------------------------------------------------------------------

def finished(layers, peak_db=-3.0, fade_seconds=2.5):
    """One gain for every layer, from their sum, and one fade to silence at the end."""
    n = max(len(x) for x in layers)
    layers = [np.pad(x, (0, n - len(x))) for x in layers]
    gain = 10 ** (peak_db / 20) / (np.max(np.abs(np.sum(layers, axis=0))) or 1.0)
    fade = np.minimum(1.0, (n - np.arange(n)) / (RATE * fade_seconds))
    fade[-int(RATE * 0.05):] = 0.0  # the last moment is silence, whatever the encoder does to it
    return [x * gain * fade for x in layers]


def write_mp3(path, samples):
    """Mono MP3 at BIT_RATE, through PyAV's LAME (docs/music-design.md §5)."""
    import av
    s = (np.clip(samples, -1, 1) * 32767).astype('<i2')
    with av.open(path, 'w', format='mp3') as out:
        stream = out.add_stream('libmp3lame', rate=RATE)
        stream.layout = 'mono'
        stream.bit_rate = BIT_RATE
        for i in range(0, len(s), 1152):
            frame = av.AudioFrame.from_ndarray(s[i:i + 1152].reshape(1, -1).copy(), format='s16', layout='mono')
            frame.sample_rate = RATE
            for packet in stream.encode(frame):
                out.mux(packet)
        for packet in stream.encode(None):
            out.mux(packet)


def write_pieces(out_dir):
    for name, piece in PIECES.items():
        for k, x in enumerate(finished(piece().layers()), start=1):
            write_mp3(os.path.join(out_dir, f'{name}.{k}.mp3'), x)
        print(f'{name}: 4 layers, {piece.LENGTH:.1f} s')
