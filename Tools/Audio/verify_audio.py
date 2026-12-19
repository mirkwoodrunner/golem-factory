"""Checks the sound files against their data (docs/audio-design.md §6, docs/music-design.md §5).

- every slot in godot/data/audio.json has its file, and every file in godot/audio/ has a slot;
- a piece of music's four layers are MP3, the same length, end in silence and peak at or under -1 dBFS, alone and
  together (decoded with PyAV, so this runs on the Python synth_music.py does);
- every slot is in Tools/Audio/audio_manifest.json, with its pack (and the pack its licence) or
  its generator, and the manifest names no slot the data lacks;
- every file is 16-bit mono 44.1 kHz WAV with its peak at or under -1 dBFS;
- a loop's end runs into its start without a click.

    <python with PyAV> Tools/Audio/verify_audio.py        # exit 0 when all hold
"""
import json
import math
import os
import struct
import sys
import wave

HERE = os.path.dirname(os.path.abspath(__file__))
GODOT = os.path.join(HERE, "..", "..", "godot")
AUDIO = os.path.join(GODOT, "audio")
PEAK_LIMIT_DB = -1.0 + 0.01  # a hair of rounding over the -1 dBFS the tools normalize to
CLICK_LIMIT = 0.08           # largest sample jump across a loop's seam, as a share of full scale
SILENT_END_DB = -60.0        # a piece's last 50 ms stays under this


def samples(path):
    with wave.open(path) as w:
        shape = (w.getnchannels(), w.getsampwidth(), w.getframerate())
        data = w.readframes(w.getnframes())
    return shape, struct.unpack("<%dh" % (len(data) // 2), data) if shape[1] == 2 else ()


def decode(path):
    """An MP3's samples, as floats from -1 to 1, and its channel count and rate."""
    import av
    import numpy as np
    with av.open(path) as f:
        stream = f.streams.audio[0]
        shape = (stream.channels, stream.rate)
        chunks = [frame.to_ndarray().reshape(-1) for frame in f.decode(stream)]
    if not chunks:
        return shape, np.zeros(0)
    x = np.concatenate(chunks).astype(np.float64)
    return shape, x / 32768.0 if np.issubdtype(chunks[0].dtype, np.integer) else x


def check_piece(name, slot, layer_files):
    """A piece's layers (docs/music-design.md §0.3, §5)."""
    import numpy as np
    problems = []
    paths = slot["layers"]
    if slot.get("path"):
        problems.append(f"{name}: a piece names its layers, not a path")
    if slot.get("loop"):
        problems.append(f"{name}: a piece ends; it isn't a loop")
    if len(paths) != 4:
        problems.append(f"{name}: {len(paths)} layers, wants 4")
    layers = []
    for k, path in enumerate(paths, start=1):
        want = f"res://audio/{name}.{k}.mp3"
        if path != want:
            problems.append(f"{name}: layer {k} is {path}, not {want}")
        file = path.split("/")[-1]
        if file not in layer_files:
            problems.append(f"{name}: no file {file} in godot/audio/")
            continue
        (channels, rate), x = decode(os.path.join(AUDIO, file))
        if (channels, rate) != (1, 44100):
            problems.append(f"{file}: {channels} ch, {rate} Hz; wants mono 44100")
        layers.append((file, x))
    if not layers:
        return problems
    lengths = {len(x) for _, x in layers}
    if len(lengths) > 1:
        problems.append(f"{name}: its layers' lengths differ: " + ", ".join(f"{f} {len(x)}" for f, x in layers))
    n = min(lengths)
    total = np.sum([x[:n] for _, x in layers], axis=0)
    for file, x in layers + [(f"{name} (all four)", total)]:
        peak = float(np.max(np.abs(x))) if len(x) else 0.0
        peak_db = 20 * math.log10(peak) if peak > 0 else -120.0
        if peak_db > PEAK_LIMIT_DB:
            problems.append(f"{file}: peaks at {peak_db:.2f} dBFS, over -1")
        end = float(np.max(np.abs(x[-2205:]))) if len(x) else 0.0
        if end > 0 and 20 * math.log10(end) > SILENT_END_DB:
            problems.append(f"{file}: doesn't end in silence ({20 * math.log10(end):.1f} dBFS in its last 50 ms)")
    return problems


def main():
    problems = []
    with open(os.path.join(GODOT, "data", "audio.json"), encoding="utf-8") as f:
        slots = json.load(f)
    with open(os.path.join(HERE, "audio_manifest.json"), encoding="utf-8") as f:
        manifest = json.load(f)

    files = {name[:-4] for name in os.listdir(AUDIO) if name.endswith(".wav")}
    layer_files = {name for name in os.listdir(AUDIO) if name.endswith(".mp3")}
    pieces = {name: slot for name, slot in slots.items() if slot.get("layers")}
    for name, slot in pieces.items():
        problems.extend(check_piece(name, slot, layer_files))
    for name in sorted(layer_files - {p.split("/")[-1] for s in pieces.values() for p in s["layers"]}):
        problems.append(f"godot/audio/{name}: no piece in audio.json names it")
    for name, slot in slots.items():
        if name in pieces:
            entry = manifest["slots"].get(name)
            if entry is None or not entry.get("generator"):
                problems.append(f"{name}: not in audio_manifest.json with its generator")
            continue
        if slot.get("path") != f"res://audio/{name}.wav":
            problems.append(f"{name}: path is {slot.get('path')}, not res://audio/{name}.wav")
        if name not in files:
            problems.append(f"{name}: no file in godot/audio/")
        entry = manifest["slots"].get(name)
        if entry is None:
            problems.append(f"{name}: not in audio_manifest.json")
        elif not entry.get("generator"):
            pack = entry.get("source", "").split("/")[0]
            if pack not in manifest["packs"] or not manifest["packs"][pack].get("licence"):
                problems.append(f"{name}: its pack '{pack}' has no licence in the manifest")
    for name in sorted(files - set(slots) - set(pieces)):
        problems.append(f"godot/audio/{name}.wav: no slot in audio.json")
    for name in sorted(set(manifest["slots"]) - set(slots)):
        problems.append(f"audio_manifest.json: {name} is no slot in audio.json")

    for name in sorted(files & set(slots)):
        (channels, width, rate), x = samples(os.path.join(AUDIO, name + ".wav"))
        if (channels, width, rate) != (1, 2, 44100):
            problems.append(f"{name}: {channels} ch, {width * 8}-bit, {rate} Hz; wants mono 16-bit 44100")
            continue
        peak = max(abs(v) for v in x) / 32768.0 if x else 0.0
        peak_db = 20 * math.log10(peak) if peak > 0 else -120.0
        if peak_db > PEAK_LIMIT_DB:
            problems.append(f"{name}: peaks at {peak_db:.2f} dBFS, over -1")
        if slots[name].get("loop") and x:
            seam = abs(x[-1] - x[0]) / 32768.0
            if seam > CLICK_LIMIT:
                problems.append(f"{name}: its loop jumps {seam:.2f} of full scale at the seam")

    for p in problems:
        print(p)
    print(f"{len(slots)} slots, {len(files)} sound files, {len(layer_files)} layer files: " + ("ok" if not problems else f"{len(problems)} problems"))
    return 1 if problems else 0


if __name__ == "__main__":
    sys.exit(main())
