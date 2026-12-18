"""The golems' voices: one short chirp for each chassis, for its hello (docs/golem-character-design.md §2).

High for the Scavenger and low for the Zeppelin. The game plays each golem's a little higher or lower
(GolemGreetings.PitchOf), so these are the middle of each chassis's range. Standard library only.

    python Tools/Audio/synth_voices.py [out_dir]     # default godot/audio/
"""
import math
import os
import random
import sys

sys.path.insert(0, os.path.dirname(__file__))
from synth_samples import RATE, apply, at, bandpass, envelope, mix, noise, scale, write_wav  # noqa: E402

REED = ((1, 1.0), (2, 0.45), (3, 0.22), (4, 0.08))
WHISTLE = ((1, 1.0), (2, 0.18), (3, 0.06))
HORN = ((1, 1.0), (2, 0.6), (3, 0.35), (4, 0.18), (5, 0.08))


def glide(points, seconds, partials, attack=0.008, release=0.05, wobble=0.0, wobble_hz=0.0):
    """A note that slides through `points`, (share of its length, Hz) pairs, and lets go at its end."""
    n = int(RATE * seconds)
    phase, out = 0.0, []
    for i in range(n):
        t = i / n
        k = next(j for j in range(1, len(points)) if t <= points[j][0])
        (t0, f0), (t1, f1) = points[k - 1], points[k]
        u = (t - t0) / (t1 - t0)
        u = u * u * (3 - 2 * u)
        f = f0 * (f1 / f0) ** u * (1 + wobble * math.sin(2 * math.pi * wobble_hz * i / RATE))
        phase += f / RATE
        level = min(1.0, i / (RATE * attack), (n - i) / (RATE * release))
        out.append(level * sum(a * math.sin(2 * math.pi * m * phase) for m, a in partials))
    return out


def breath(seconds, low, high, decay, rng):
    n = int(RATE * seconds)
    return apply(bandpass(noise(seconds, rng), low, high), envelope(n, 0.01, decay))


def scavenger(rng):
    """Two quick whistled notes, the second going up: "bi-deep"."""
    a = glide([(0, 1040), (1, 1175)], 0.07, WHISTLE, release=0.03)
    b = glide([(0, 1175), (0.4, 1397), (1, 1760)], 0.13, WHISTLE, release=0.06)
    return mix(at(scale(a, 0.7), 0.0, 0.26), at(scale(b, 1.0), 0.095, 0.26))


def overclocker(rng):
    """A wound spring let go: a fast trill that rises."""
    a = glide([(0, 784), (0.6, 988), (1, 1175)], 0.24, REED, wobble=0.07, wobble_hz=34, release=0.07)
    return at(a, 0.0, 0.28)


def presser(rng):
    """A small steam whistle: one round toot, with its breath."""
    toot = glide([(0, 494), (0.2, 587), (0.8, 587), (1, 554)], 0.24, WHISTLE, attack=0.02, release=0.08)
    return at(mix(scale(toot, 1.0), scale(breath(0.24, 1500, 5000, 0.07, rng), 0.28)), 0.0, 0.28)


def hauler(rng):
    """A short engine's purr that ends as a question."""
    a = glide([(0, 294), (0.5, 330), (1, 440)], 0.28, REED, attack=0.015, release=0.08)
    purr = [v * (0.62 + 0.38 * math.sin(2 * math.pi * 26 * i / RATE)) for i, v in enumerate(a)]
    return at(purr, 0.0, 0.32)


def zeppelin(rng):
    """A ship's horn heard from a long way off: low, and up a step."""
    a = glide([(0, 196), (0.45, 196), (0.6, 247), (1, 247)], 0.42, HORN, attack=0.04, release=0.14)
    return at(mix(scale(a, 1.0), scale(breath(0.42, 400, 1400, 0.18, rng), 0.12)), 0.0, 0.46)


VOICES = {"scavenger": scavenger, "overclocker": overclocker, "presser": presser, "hauler": hauler, "zeppelin": zeppelin}


def main():
    out_dir = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(__file__), "..", "..", "godot", "audio")
    os.makedirs(out_dir, exist_ok=True)
    for name, make in VOICES.items():
        write_wav(os.path.join(out_dir, f"voice.{name}.wav"), scale(make(random.Random(name)), 10 ** (-3.0 / 20)))
    print(f"wrote {len(VOICES)} voices to {out_dir}")


if __name__ == "__main__":
    main()
