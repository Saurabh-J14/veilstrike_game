"""
Veilstrike - real gunshot recordings from "The Free Firearm Sound Library" (Prepared SFX Library, CC0,
Ben Jaszczak, Brian Nelson, Kevin Heras, Matthew Nanney - https://opengameart.org/content/the-free-firearm-sound-library).

    python import_firearm_sfx.py "<path to Prepared SFX Library>" <Art/Audio dir> [--list]

The library is 24-bit / 96 kHz stereo takes, several seconds long, with one or more shots each. This script finds
every shot (loudness onsets), cuts the cleanest one with its natural tail, sums to mono, resamples to 44.1 kHz and
writes 16-bit WAVs under the names the game already uses (Rifle_Shot.wav, ...). --list just prints the shots found.
The library has no reload / handling recordings: those stay procedural (make_sfx.py).
"""
import os
import struct
import sys
import wave

import numpy as np

SR = 44100

# game file          library take                       tail (s)  which shot  extra processing
SHOTS = {
    "Rifle_Shot":        ("AK-47/C_28P.wav",                1.4, 0, None),        # 7.62x39 rifle, near
    "Guard_Shot":        ("AK-47/C_31P.wav",                1.8, 0, None),        # same rifle, mid distance
    "Carbine_Shot":      ("AR-15/D_32P.wav",                1.3, 0, None),        # 5.56 carbine, near
    "SMG_Shot":          ("Carl Gustav M45/G_31P.wav",      0.9, 0, None),        # 9mm SMG, near
    "Shotgun_Shot":      ("Nova/O_21P.wav",                 1.6, 0, None),        # 12 gauge pump, near
    "Sniper_Shot":       ("Mosin Nagant/M_21P.wav",         2.6, 0, None),        # 7.62x54R bolt rifle, near
    "Pistol_Suppressed": ("Walther PPQ/X_39P.wav",          0.45, 0, "suppress"),  # 9mm pistol, muffled
}


def read_wav(path):
    """24/16-bit PCM WAV -> float mono, sample rate."""
    b = open(path, "rb").read()
    i, ch, sr, bits, data = 12, 2, 96000, 24, None
    while i < len(b) - 8:
        cid = b[i:i + 4]
        sz = struct.unpack("<I", b[i + 4:i + 8])[0]
        if cid == b"fmt ":
            _, ch, sr, _, _, bits = struct.unpack("<HHIIHH", b[i + 8:i + 24])
        elif cid == b"data":
            data = b[i + 8:i + 8 + sz]
            break
        i += 8 + sz + (sz & 1)
    if bits == 24:
        a = np.frombuffer(data[: len(data) // 3 * 3], dtype=np.uint8).reshape(-1, 3).astype(np.int32)
        v = a[:, 0] | (a[:, 1] << 8) | (a[:, 2] << 16)
        v = np.where(v & 0x800000, v - 0x1000000, v).astype(np.float64) / 8388608.0
    else:
        v = np.frombuffer(data, dtype=np.int16).astype(np.float64) / 32768.0
    v = v[: len(v) // ch * ch].reshape(-1, ch).mean(axis=1)
    return v, sr


def resample(x, sr_in, sr_out=SR):
    """Band-limit with an FFT low-pass, then linear-interpolate to the new rate."""
    X = np.fft.rfft(x)
    f = np.fft.rfftfreq(len(x), 1 / sr_in)
    X[f > sr_out * 0.45] = 0
    x = np.fft.irfft(X, len(x))
    t = np.arange(0, len(x) / sr_in, 1 / sr_out)
    return np.interp(t, np.arange(len(x)) / sr_in, x)


def onsets(x, sr, gap=0.12):
    """Times of shots: envelope jumps above 35% of the take's peak, at least `gap` apart."""
    env = np.abs(x)
    thr = env.max() * 0.35
    idx = np.flatnonzero(env > thr)
    out, last = [], -1e9
    for k in idx:
        if k - last > gap * sr:
            out.append(k)
        last = k
    return out


def lowpass(x, hz, sr=SR):
    X = np.fft.rfft(x)
    f = np.fft.rfftfreq(len(x), 1 / sr)
    X *= 1 / (1 + (f / hz) ** 4)
    return np.fft.irfft(X, len(x))


def cut(x, sr, at, tail):
    start = max(0, at - int(0.004 * sr))
    seg = x[start:start + int((tail + 0.004) * sr)].copy()
    n = len(seg)
    fade = int(min(0.25, tail * 0.3) * sr)
    seg[n - fade:] *= np.linspace(1, 0, fade) ** 2
    seg[: int(0.001 * sr)] *= np.linspace(0, 1, int(0.001 * sr))
    return seg


def suppress(x):
    """Pistol -> suppressed pistol: kill the blast top end, shorten the tail, keep the slide clack."""
    t = np.arange(len(x)) / SR
    y = lowpass(x, 1800) * np.exp(-t / 0.05)
    clack = (x - lowpass(x, 3500)) * 0.25 * np.exp(-np.maximum(t - 0.015, 0) / 0.02)
    return y + clack


def save(out, name, x, peak=0.9):
    x = x - x.mean()
    x = x / (np.abs(x).max() + 1e-9) * peak
    data = (np.clip(x, -1, 1) * 32767).astype(np.int16)
    with wave.open(os.path.join(out, name + ".wav"), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(data.tobytes())
    print(f"  {name}.wav  {len(x) / SR:.2f}s")


def main(lib, out, list_only=False):
    for name, (take, tail, which, fx) in SHOTS.items():
        x, sr = read_wav(os.path.join(lib, take))
        on = onsets(x, sr)
        if list_only:
            print(f"{name:18s} {take:32s} shots at " + ", ".join(f"{k / sr:.2f}s" for k in on))
            continue
        seg = resample(cut(x, sr, on[min(which, len(on) - 1)], tail), sr)
        if fx == "suppress":
            seg = suppress(seg)
        else:
            # gentle saturation: real blasts are very peaky, this gives them the dense punch game gunshots have
            seg = seg / (np.abs(seg).max() + 1e-9)
            seg = np.tanh(2.2 * seg) / np.tanh(2.2)
        save(out, name, seg)


if __name__ == "__main__":
    if len(sys.argv) < 3:
        print(__doc__)
        sys.exit(1)
    main(sys.argv[1], sys.argv[2], "--list" in sys.argv)
