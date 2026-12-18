"""Sounds of the screens that no CC0 pack gave: photo mode's shutter (docs/photo-milestones-design.md §1).

Standard library only.

    python Tools/Audio/synth_ui.py [out_dir]     # default godot/audio/
"""
import os
import random
import sys

sys.path.insert(0, os.path.dirname(__file__))
from synth_samples import RATE, apply, at, bandpass, envelope, mix, noise, scale, tone, write_wav  # noqa: E402


def click(rng, seconds, low, high, decay):
    """One sharp tick of metal on metal."""
    return apply(bandpass(noise(seconds, rng), low, high), envelope(int(RATE * seconds), 0.0004, decay))


def shutter(rng):
    """A camera's shutter: the blade opening, a short whirr, and the blade closing, a little lower."""
    first = click(rng, 0.06, 2800, 9000, 0.008)
    whirr = apply(bandpass(noise(0.07, rng), 1200, 4000), envelope(int(RATE * 0.07), 0.01, 0.03))
    second = click(rng, 0.08, 1800, 6500, 0.012)
    body = tone(190, 0.12, attack=0.001, decay=0.03, partials=((1, 1.0), (2.7, 0.3)))
    return mix(at(scale(first, 0.9), 0.0, 0.2), at(scale(whirr, 0.18), 0.012, 0.2),
               at(scale(second, 0.8), 0.07, 0.2), at(scale(body, 0.35), 0.07, 0.2))


SOUNDS = {"ui.shutter": shutter}


def main():
    out_dir = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(__file__), "..", "..", "godot", "audio")
    os.makedirs(out_dir, exist_ok=True)
    for slot, make in SOUNDS.items():
        write_wav(os.path.join(out_dir, slot + ".wav"), scale(make(random.Random(slot)), 10 ** (-3.0 / 20)))
    print(f"wrote {len(SOUNDS)} sounds to {out_dir}")


if __name__ == "__main__":
    main()
