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


# --- Writing a piece down ---------------------------------------------------------------------------------------------

LETTERS = ['C', 'C#', 'D', 'Eb', 'E', 'F', 'F#', 'G', 'Ab', 'A', 'Bb', 'B']
QUALITIES = {'': (0, 4, 7), 'm': (0, 3, 7), '7': (0, 4, 7, 10), 'dim': (0, 3, 6)}


def midi(note):
    """'A4' is 69."""
    return 69 + NAMES[note[:-1]] + 12 * (int(note[-1]) - 4)


def note_of(m):
    return LETTERS[m % 12] + str(m // 12 - 1)


def chord(symbol):
    """A chord written as 'Am', 'C7' or 'Bb', voiced as The Workshop's are: the pad from Bb2, the bass from G1, the
    music box's arpeggio from Bb4, up and back."""
    root = symbol[:2] if len(symbol) > 1 and symbol[1] in '#b' else symbol[:1]
    intervals = QUALITIES[symbol[len(root):]]
    r = NAMES[root] + 9  # C is 0

    def placed(low, steps):
        base = midi(low)
        return sorted(base + (r + s - base) % 12 for s in steps)

    pad = placed('Bb2', intervals[:2] + intervals[-1:])  # a seventh chord's pad leaves its fifth out
    arp = placed('Bb4', intervals)
    if len(arp) == 3:
        arp = arp + [arp[1]]
    else:  # a seventh chord's arpeggio starts on its root
        k = next(i for i, m in enumerate(arp) if m % 12 == r % 12)
        arp = arp[k:] + [m + 12 for m in arp[:k]]
    return tuple(note_of(m) for m in pad), note_of(placed('G1', (0,))[0]), tuple(note_of(m) for m in arp)


def melody(*bars):
    """Each bar as 'A5:1.5 F5:.5 D5:2': a note and how many beats it lasts, one after another; 'r' is a rest."""
    out = []
    for bar in bars:
        beat, notes = 0.0, []
        for word in bar.split():
            note, beats = word.split(':')
            if note != 'r':
                notes.append((beat, float(beats), note))
            beat += float(beats)
        out.append(notes)
    return out


# --- The engine every piece shares ------------------------------------------------------------------------------------
# A piece is sections of bars, a chord to each bar, and the same four layers (docs/music-design.md §1). The sections'
# names say how a layer plays them: 'intro' and 'outro' are the music box alone, thinning at the end; 'B' is the bright
# middle (the box a note higher, the ticks lighter); 'C' is the bridge (softer, a ratchet every bar); "A''" is the theme's
# return, with a high answer.

class Piece:
    BPM = 90
    METER = 4  # beats in a bar
    SEED = 'piece'
    CH = {}  # chord: pad voicing, bass root, arpeggio
    SECTIONS = []  # (name, chords, melody or None)
    FINAL = (('D3', 'F3', 'A3', 'D4'), 'D2', 'D5')  # the held chord: pad, bass, the music box's last note
    BASS = ((0, 1.0), (2, 1.5), (3, 1.0))  # (beat, times the root), in the main sections
    BASS_SOFT = ((0, 1.0), (2, 1.0))  # in the bridge and the outro
    BOX_PER_BEAT = 2  # the music box's notes a beat in the main sections: eighths
    TICK, TOCK = 0.16, 0.07  # the clockwork's levels
    TUNE = 0.11  # the celesta's level outside the bridge

    @classmethod
    def beat(cls):
        return 60 / cls.BPM

    @classmethod
    def bar(cls):
        return cls.beat() * cls.METER

    @classmethod
    def bar_count(cls):
        return sum(len(c) for _, c, _ in cls.SECTIONS) + 2  # and the held chord

    @classmethod
    def length(cls):
        return cls.bar_count() * cls.bar() + 3.0

    def __init__(self):
        self.BEAT, self.BAR, self.BARS, self.LENGTH = self.beat(), self.bar(), self.bar_count(), self.length()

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
            eighths = self.BOX_PER_BEAT * self.METER
            steps = self.METER if name == 'intro' else (max(0, eighths - 2 * i) if name == 'outro' else eighths)
            for s in range(steps):
                note = arp[s % len(arp)]
                if name == 'B' and s % len(arp) == 2:
                    note = note[:-1] + str(int(note[-1]) + 1)
                t.put(tone(freq(note), BEAT * 1.5, attack=0.002, decay=0.3, partials=MUSIC_BOX),
                      0.12 if name != 'C' else 0.09, b * BAR + s * (BAR / steps))
        end = (self.BARS - 2) * BAR
        pad, _, box = self.FINAL
        for v in pad:
            t.put(tone(freq(v), 2 * BAR + 2, attack=0.6, decay=3.5, partials=PAD, detune=0.002), 0.10, end)
        t.put(tone(freq(box), 4.0, attack=0.002, decay=1.6, partials=MUSIC_BOX), 0.14, end)
        return t.x

    def layer2(self):
        """The plucked bass: the factory has a pulse."""
        BAR, BEAT = self.BAR, self.BEAT
        t = Track(self.LENGTH)
        for name, b, c, _, i, n in self.bars():
            if name == 'intro':
                continue
            root = freq(self.CH[c][1])
            for beat, mult in (self.BASS if name not in ('C', 'outro') else self.BASS_SOFT):
                t.put(tone(root * mult, BEAT * 1.5, attack=0.004, decay=0.35, partials=PLUCK),
                      0.30 if beat == 0 else 0.2, b * BAR + beat * BEAT)
        t.put(tone(freq(self.FINAL[1]), 2 * BAR, attack=0.004, decay=2.0, partials=PLUCK), 0.3, (self.BARS - 2) * BAR)
        return t.x

    def layer3(self, rng):
        """The clockwork: a tick on the beat, a tock off it, and a ratchet at a section's end."""
        BAR, BEAT = self.BAR, self.BEAT
        t = Track(self.LENGTH)
        for name, b, c, _, i, n in self.bars():
            if name in ('intro', 'outro'):
                continue
            for beat in range(self.METER):
                t0 = b * BAR + beat * BEAT
                L = 0.08
                k = int(RATE * L)
                if name != 'B':  # B is lighter: the tocks only
                    tick = mix(tone(1800, L, attack=0.0005, decay=0.012, partials=((1, 1.0), (2.4, 0.3))),
                               bandpass(noise(L, rng), 2000, 7000) * envelope(k, 0.0005, 0.006))
                    t.put(tick, self.TICK, t0)
                t.put(tone(1200, L, attack=0.0005, decay=0.01, partials=((1, 1.0), (2.7, 0.2))), self.TOCK, t0 + BEAT / 2)
            if i == n - 1 or name == 'C':  # every bar of the bridge, too
                for k2 in range(4):
                    m = int(RATE * 0.03)
                    t.put(bandpass(noise(0.03, rng), 3000, 9000) * envelope(m, 0.0003, 0.004), 0.06,
                          b * BAR + (self.METER - 0.5) * BEAT + k2 * BEAT / 8)
        return t.x

    def layer4(self):
        """The celesta's tune: the big factory sings."""
        BAR, BEAT = self.BAR, self.BEAT
        t = Track(self.LENGTH)
        for name, b, c, mel, i, n in self.bars():
            if not mel:
                continue
            for beat, beats, note in mel:
                level = self.TUNE if name != 'C' else 0.09
                t.put(tone(freq(note), beats * BEAT + 1.0, attack=0.01, decay=0.9, partials=CELESTA, detune=0.001),
                      level, b * BAR + beat * BEAT)
                if name == "A''" and beats >= 2:  # the return, with a high answer
                    t.put(tone(freq(note) * 2, beats * BEAT, attack=0.01, decay=0.7, partials=CELESTA), 0.04,
                          b * BAR + (beat + 1) * BEAT)
        return t.x

    def layers(self):
        rng = random.Random(self.SEED)
        return [self.layer1(), self.layer2(), self.layer3(rng), self.layer4()]


# --- The Workshop -----------------------------------------------------------------------------------------------------
# The game's first piece: D minor at 90 beats a minute, today's instruments. Intro 4 bars, A 8, B 8 (F major), A' 8,
# C 8 (the bridge), A'' 8, outro 4, and a held chord. About 2 minutes 16 seconds.

class Workshop(Piece):
    SEED = 'workshop'
    CH = {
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


# --- The Belt Line ----------------------------------------------------------------------------------------------------
# Joins with the tower's first stage. A minor at 100, the bass off the beat like goods on a belt, and the falling
# chords of a march (Am G F E). B is in C major. About 2 minutes 3 seconds.

class BeltLine(Piece):
    BPM = 100
    SEED = 'belt-line'
    CH = {c: chord(c) for c in ('Am', 'G', 'F', 'E', 'C', 'Dm', 'Bb')}
    BASS = ((0, 1.0), (1.5, 1.0), (2, 1.5), (3, 1.0), (3.5, 1.5))
    FINAL = (('A2', 'C3', 'E3', 'A3'), 'A1', 'A5')
    A_CH = ['Am', 'G', 'F', 'E', 'Am', 'C', 'Dm', 'E']
    A_MEL = melody('E5:1 A5:1 C6:1.5 B5:.5', 'B5:2 G5:1 D5:1', 'C6:1 A5:1 F5:1.5 E5:.5', 'E5:1 G#5:1 B5:2',
                   'A5:1 C6:1 E6:1.5 D6:.5', 'C6:2 G5:1 E5:1', 'F5:1 A5:1 D6:1 C6:1', 'B5:3 G#5:1')
    B_CH = ['C', 'G', 'Am', 'F', 'C', 'G', 'F', 'G']
    B_MEL = melody('G5:3 E5:1', 'D5:1 G5:1 B5:2', 'C6:1.5 B5:.5 A5:2', 'F5:3 A5:1',
                   'E5:1 G5:1 C6:2', 'B5:1.5 A5:.5 G5:1 D5:1', 'A5:1 F5:1 C6:2', 'B5:2 D6:1 B5:1')
    C_CH = ['Dm', 'Am', 'Bb', 'E', 'Dm', 'Am', 'F', 'E']
    C_MEL = melody('D5:4', 'E5:4', 'F5:2 D5:2', 'E5:2 G#5:2', 'A5:4', 'C6:4', 'A5:2 F5:2', 'E5:4')
    A2_MEL = A_MEL[:4] + melody('E5:1 A5:1 C6:2', 'E5:2 C5:1 G5:1') + A_MEL[6:]
    SECTIONS = [('intro', ['Am', 'G', 'F', 'E'], None), ('A', A_CH, A_MEL), ('B', B_CH, B_MEL), ("A'", A_CH, A2_MEL),
                ('C', C_CH, C_MEL), ("A''", A_CH, A_MEL), ('outro', ['Am', 'F', 'Dm', 'E'], None)]


# --- The Steam Waltz --------------------------------------------------------------------------------------------------
# Joins with the second stage, the Movement. F major in three at 108: the bass on one, its fifth on two and three.
# B turns to D minor. About 1 minute 53 seconds.

class SteamWaltz(Piece):
    BPM = 108
    METER = 3
    SEED = 'steam-waltz'
    CH = {c: chord(c) for c in ('F', 'C', 'C7', 'Bb', 'Dm', 'A', 'Gm')}
    BASS = ((0, 1.0), (1, 1.5), (2, 1.5))
    BASS_SOFT = ((0, 1.0),)
    FINAL = (('F3', 'A3', 'C4', 'F4'), 'F2', 'F5')
    A_CH = ['F', 'F', 'C', 'C', 'C', 'C7', 'F', 'F', 'Bb', 'Bb', 'F', 'F', 'C', 'C7', 'F', 'F']
    A_MEL = melody('A5:2 C6:1', 'A5:2 F5:1', 'G5:1 A5:1 Bb5:1', 'G5:3', 'E5:2 G5:1', 'Bb5:2 G5:1', 'A5:2 G5:1', 'F5:3',
                   'D6:2 C6:1', 'Bb5:2 F5:1', 'A5:1 C6:1 F6:1', 'C6:3', 'Bb5:2 A5:1', 'G5:2 E5:1', 'F5:3', 'F5:2')
    B_CH = ['Dm', 'Dm', 'A', 'A', 'Dm', 'Dm', 'Gm', 'A', 'Bb', 'Bb', 'F', 'F', 'Gm', 'C', 'F', 'C']
    B_MEL = melody('F5:2 E5:1', 'D5:2 A5:1', 'E5:2 A5:1', 'G5:2 E5:1', 'F5:1 A5:1 D6:1', 'C6:2 A5:1', 'Bb5:2 G5:1',
                   'A5:3', 'D6:2 Bb5:1', 'F5:2 Bb5:1', 'A5:2 C6:1', 'F5:3', 'G5:1 Bb5:1 D6:1', 'C6:2 E5:1', 'F5:3',
                   'G5:2 E5:1')
    C_CH = ['Gm', 'Dm', 'Bb', 'C', 'Gm', 'Dm', 'Gm', 'A']
    C_MEL = melody('G5:3', 'F5:3', 'D5:3', 'E5:3', 'Bb5:3', 'A5:3', 'G5:2 E5:1', 'E5:3')
    SECTIONS = [('intro', ['F', 'C', 'F', 'C'], None), ('A', A_CH, A_MEL), ('B', B_CH, B_MEL), ('C', C_CH, C_MEL),
                ("A''", A_CH, A_MEL), ('outro', ['F', 'Bb', 'C', 'F'], None)]


# --- Aether Lamps -----------------------------------------------------------------------------------------------------
# Joins with the third stage, the tower's lights. E minor at 96, the bass walking root, fifth, octave, fifth.
# B is in G major. About 2 minutes 8 seconds.

class AetherLamps(Piece):
    BPM = 96
    SEED = 'aether-lamps'
    CH = {c: chord(c) for c in ('Em', 'C', 'G', 'D', 'Am', 'B')}
    BASS = ((0, 1.0), (1, 1.5), (2, 2.0), (3, 1.5))
    FINAL = (('E3', 'G3', 'B3', 'E4'), 'E2', 'E5')
    A_CH = ['Em', 'C', 'G', 'D', 'Em', 'C', 'Am', 'B']
    A_MEL = melody('B5:1.5 G5:.5 E5:1 G5:1', 'C6:2 B5:1 G5:1', 'D6:1.5 B5:.5 G5:2', 'A5:1 F#5:1 D5:2',
                   'E5:1 G5:1 B5:1 E6:1', 'E6:1.5 D6:.5 C6:2', 'C6:1 B5:1 A5:1 E5:1', 'F#5:2 D#5:2')
    B_CH = ['G', 'D', 'Em', 'C', 'G', 'D', 'C', 'D']
    B_MEL = melody('D6:3 B5:1', 'A5:2 F#5:1 A5:1', 'G5:1.5 F#5:.5 E5:2', 'G5:3 E5:1',
                   'B5:1 D6:1 B5:2', 'A5:1.5 B5:.5 A5:1 F#5:1', 'E5:1 G5:1 C6:2', 'D6:2 A5:1 F#5:1')
    C_CH = ['Am', 'Em', 'C', 'B', 'Am', 'Em', 'C', 'B']
    C_MEL = melody('A5:4', 'G5:4', 'E5:2 G5:2', 'F#5:4', 'C6:4', 'B5:4', 'G5:2 E5:2', 'D#5:4')
    A2_MEL = A_MEL[:4] + melody('E5:1 G5:1 B5:2', 'G5:1.5 E5:.5 C6:2') + A_MEL[6:]
    SECTIONS = [('intro', ['Em', 'C', 'G', 'B'], None), ('A', A_CH, A_MEL), ('B', B_CH, B_MEL), ("A'", A_CH, A2_MEL),
                ('C', C_CH, C_MEL), ("A''", A_CH, A_MEL), ('outro', ['Em', 'C', 'Am', 'B'], None)]


# --- Lamplight --------------------------------------------------------------------------------------------------------
# The night's piece: it plays while the street's lamps are lit (docs/music-design.md §2, decision 4). G minor at 66,
# the music box in quarters over the pad, the bass only on one and three, the ticks soft, the tune low and long.
# B is in B-flat major. About 2 minutes 7 seconds.

class Lamplight(Piece):
    BPM = 66
    SEED = 'lamplight'
    CH = {c: chord(c) for c in ('Gm', 'Eb', 'Bb', 'F', 'Cm', 'D')}
    BOX_PER_BEAT = 1
    BASS = ((0, 1.0), (2, 1.5))
    BASS_SOFT = ((0, 1.0),)
    TICK, TOCK = 0.07, 0.04
    TUNE = 0.08
    FINAL = (('G2', 'Bb2', 'D3', 'G3'), 'G1', 'G5')
    A_CH = ['Gm', 'Eb', 'Bb', 'F', 'Gm', 'Eb', 'Cm', 'D']
    A_MEL = melody('D5:2 G5:2', 'Bb5:3 G5:1', 'F5:2 D5:2', 'A5:3 F5:1', 'G5:2 Bb5:2', 'G5:1.5 F5:.5 Eb5:2',
                   'Eb5:2 C5:2', 'D5:2 F#5:2')
    B_CH = ['Bb', 'F', 'Gm', 'Eb', 'Bb', 'F', 'Eb', 'F']
    B_MEL = melody('F5:3 D5:1', 'C5:2 F5:2', 'G5:2 Bb5:2', 'G5:4', 'D6:2 Bb5:2', 'A5:2 F5:2', 'G5:2 Bb5:2', 'A5:4')
    A2_MEL = A_MEL[:6] + melody('Eb5:2 G5:2', 'F#5:2 A5:2')
    SECTIONS = [('intro', ['Gm', 'Eb', 'Bb', 'D'], None), ('A', A_CH, A_MEL), ('B', B_CH, B_MEL), ("A'", A_CH, A2_MEL),
                ('outro', ['Gm', 'Eb', 'Cm', 'D'], None)]


# --- The Clock Tower --------------------------------------------------------------------------------------------------
# The tower's piece: it joins when the tower is finished and plays first after the finale. D major, the fanfare's
# key, at 84. The theme is the finale's lantern tune, and it ends each time on the fanfare's four notes going up.
# B is in G major; the bridge turns to B minor. About 2 minutes 26 seconds.

class ClockTowerPiece(Piece):
    BPM = 84
    SEED = 'clock-tower'
    CH = {c: chord(c) for c in ('D', 'G', 'A', 'Bm', 'Em', 'F#m')}
    FINAL = (('D3', 'F#3', 'A3', 'D4'), 'D2', 'D6')
    A_CH = ['D', 'G', 'A', 'Bm', 'G', 'A', 'D', 'D']
    A_MEL = melody('D6:1 A5:1 F#5:2', 'B5:2 A5:1 G5:1', 'E5:3 A5:1', 'F#5:2 A5:1 B5:1', 'D6:2 B5:2',
                   'A5:2 E5:1 C#6:1', 'D5:1 F#5:1 A5:1 D6:1', 'D6:4')
    B_CH = ['G', 'D', 'Em', 'Bm', 'G', 'D', 'A', 'A']
    B_MEL = melody('B5:3 G5:1', 'A5:2 F#5:2', 'G5:1 B5:1 E6:2', 'D6:2 B5:1 F#5:1', 'G5:1 B5:1 D6:2',
                   'F#5:1.5 G5:.5 A5:2', 'E5:1 A5:1 C#6:1 E6:1', 'C#6:2 A5:1 E5:1')
    C_CH = ['Bm', 'F#m', 'G', 'D', 'Em', 'Bm', 'G', 'A']
    C_MEL = melody('B5:4', 'A5:4', 'G5:2 B5:2', 'F#5:4', 'E5:4', 'F#5:4', 'G5:2 B5:2', 'A5:4')
    A2_MEL = A_MEL[:4] + melody('B5:2 G5:2', 'A5:2 C#6:1 E6:1') + A_MEL[6:]
    SECTIONS = [('intro', ['D', 'Bm', 'G', 'A'], None), ('A', A_CH, A_MEL), ('B', B_CH, B_MEL), ("A'", A_CH, A2_MEL),
                ('C', C_CH, C_MEL), ("A''", A_CH, A_MEL), ('outro', ['D', 'G', 'A', 'D'], None)]


PIECES = {'music.workshop': Workshop, 'music.belts': BeltLine, 'music.waltz': SteamWaltz, 'music.lamps': AetherLamps,
          'music.night': Lamplight, 'music.tower': ClockTowerPiece}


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
        print(f'{name}: 4 layers, {piece.length():.1f} s')
