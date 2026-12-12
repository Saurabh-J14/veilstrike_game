"""
Veilstrike - real reload / handling sounds from CC0 recordings, cut into parts and laid out to fit each gun's
reload time (WeaponDefinition.reloadSeconds), so the last click lands just before the magazine counter refills.

    python import_reload_sfx.py <folder with the 4 source WAVs> <Art/Audio dir>

Sources (all CC0 - public domain, no attribution required; credited here anyway):
  - "Gun reload sounds" by SpringySpringo, https://opengameart.org/content/gun-reload-sounds
        assaultriflereload1_0.wav, gunreload1.wav, shotguncock_0.wav   (recorded with airsoft guns)
  - "Handgun Reload Sound Effect" by zer0_sol, https://opengameart.org/content/handgun-reload-sound-effect
        reload.wav   (magazine dropped, new magazine in, slide racked)

Writes 16-bit mono 44.1 kHz WAVs under the names the game already uses (Reload_Rifle.wav, ...).
"""
import os
import sys
import wave

import numpy as np

SR = 44100

# reload time of each gun (WeaponStats / Data/Weapons) - the sounds are laid out to finish before it
RELOAD_SECONDS = {"Pistol": 1.6, "SMG": 2.0, "Carbine": 2.2, "Rifle": 2.5, "Shotgun": 3.2, "Sniper": 3.2}


def load(folder, name):
    w = wave.open(os.path.join(folder, name))
    assert w.getsampwidth() == 2, name
    x = np.frombuffer(w.readframes(w.getnframes()), dtype=np.int16).reshape(-1, w.getnchannels()).mean(1) / 32768.0
    assert w.getframerate() == SR, name
    return x


def seg(x, start, end, pitch=1.0, gain=1.0):
    """Cut [start, end) seconds with short fades; pitch > 1 = higher and shorter (lighter gun)."""
    s = x[int(start * SR):int(end * SR)].copy()
    if pitch != 1.0:
        idx = np.arange(0, len(s) - 1, pitch)
        s = np.interp(idx, np.arange(len(s)), s)
    fi, fo = int(0.004 * SR), min(int(0.04 * SR), len(s) // 3)
    s[:fi] *= np.linspace(0, 1, fi)
    s[-fo:] *= np.linspace(1, 0, fo)
    return s * gain


def lay(total, parts):
    """parts: [(time_s, samples)] mixed into a buffer of `total` seconds."""
    out = np.zeros(int(total * SR))
    for t, s in parts:
        i = int(t * SR)
        n = min(len(s), len(out) - i)
        out[i:i + n] += s[:n]
    return out


def lowpass(x, hz):
    a = np.exp(-2 * np.pi * hz / SR)
    y = np.empty_like(x)
    acc = 0.0
    for i, v in enumerate(x):
        acc = (1 - a) * v + a * acc
        y[i] = acc
    return y


def room(x, amount=0.12):
    """A touch of small-room ambience so the dry close-mic clicks sit with the reverberant gunshots."""
    rng = np.random.default_rng(3)
    n = int(0.18 * SR)
    ir = rng.standard_normal(n) * np.exp(-np.linspace(0, 7, n))
    ir = lowpass(ir, 3500)
    ir /= np.abs(ir).sum() / 6
    wet = np.convolve(x, ir)[:len(x)]
    return x + wet * amount


def save(folder, name, x, peak=0.6):
    """Reloads sit well under the gunshots (peak 0.9). Gentle limiter for the clipped source peaks."""
    x = np.tanh(x * 1.2) / np.tanh(1.2)
    x = x / max(1e-6, np.abs(x).max()) * peak
    tail = np.nonzero(np.abs(x) > 0.002)[0]
    x = x[:tail[-1] + int(0.05 * SR)] if len(tail) else x
    path = os.path.join(folder, name + ".wav")
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes((np.clip(x, -1, 1) * 32767).astype(np.int16).tobytes())
    print(f"{name:16s} {len(x) / SR:4.2f}s  (reload {RELOAD_SECONDS.get(name.replace('Reload_', ''), 0):.1f}s)")


def main(src, out):
    ar = load(src, "assaultriflereload1_0.wav")
    alt = load(src, "gunreload1.wav")
    hg = load(src, "reload.wav")
    sg = load(src, "shotguncock_0.wav")

    # rifle take: mag out (quiet) | mag in | charging handle pulled and released
    def ar_out(p=1.0, g=1.0): return seg(ar, 0.24, 0.58, p, g * 1.6)   # quiet in the source: lift it
    def ar_in(p=1.0, g=1.0): return seg(ar, 1.00, 1.19, p, g)
    def ar_charge(p=1.0, g=1.0): return seg(ar, 1.18, 1.56, p, g)
    # pistol take: mag drop | mag in | slide rack
    def hg_in(p=1.0, g=1.0): return seg(hg, 1.02, 1.15, p, g)
    slap = seg(alt, 1.26, 1.58)                                   # heavy hand slap / bolt home

    # AK-style rifle: heavier, slower - pitched down a little
    save(out, "Reload_Rifle", room(lay(2.5, [(0.20, ar_out(0.93)), (1.30, ar_in(0.93)), (1.90, ar_charge(0.92))])))
    # carbine: same mechanism, lighter
    save(out, "Reload_Carbine", room(lay(2.2, [(0.18, ar_out(1.03)), (1.10, ar_in(1.03)), (1.65, ar_charge(1.04))])))
    # SMG: small and snappy
    save(out, "Reload_SMG", room(lay(2.0, [(0.12, ar_out(1.1)), (0.95, ar_in(1.12)), (1.45, ar_charge(1.12, 0.9))])))
    # pistol: the real handgun take, as recorded
    save(out, "Reload_Pistol", room(lay(1.6, [(0.42, seg(hg, 0.50, 1.50))]), 0.08))
    # shotgun: four shells pressed into the tube, then the pump
    shells = [(0.30 + i * 0.52, hg_in(1.35 + 0.04 * (i % 2), 0.85)) for i in range(4)]
    save(out, "Reload_Shotgun", room(lay(3.2, shells + [(2.55, seg(sg, 0.0, 0.47))])))
    # bolt-action sniper: bolt up and back, magazine in, bolt forward and locked
    save(out, "Reload_Sniper", room(lay(3.2, [(0.20, ar_charge(0.82)), (1.45, ar_in(0.88)), (2.45, ar_charge(0.85, 0.8)),
                                              (2.70, slap * 0.7)])))
    # generic fallback the builder uses when a gun has none of its own
    save(out, "Reload", room(lay(2.2, [(0.18, ar_out()), (1.10, ar_in()), (1.65, ar_charge())])))


if __name__ == "__main__":
    if len(sys.argv) < 3:
        sys.exit(__doc__)
    main(sys.argv[1], sys.argv[2])
