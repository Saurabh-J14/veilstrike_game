"""
Veilstrike - procedural sound effects, v2 (no downloads, all original).

    python make_sfx.py <output_dir>

Writes 16-bit mono 44.1 kHz WAVs. Techniques: band-limited noise bursts, pitch-dropping body
"boom", tanh saturation, synthetic outdoor reverb (convolution with a decaying noise impulse)
and a slap-back echo. Footsteps are heel + toe hits with gravel grains.
Swap any file for a real recording later - keep the same name.
"""
import os
import sys
import wave

import numpy as np

SR = 44100
rng = np.random.default_rng(11)


# ----------------------------------------------------------------- basic DSP (numpy only)
def n(sec):
    return int(sec * SR)


def noise(sec):
    return rng.standard_normal(n(sec))


def fft_filter(x, lo=None, hi=None, slope=4):
    """Smooth band-pass in the frequency domain (lo/hi in Hz, None = open)."""
    X = np.fft.rfft(x)
    f = np.fft.rfftfreq(len(x), 1 / SR) + 1e-6
    g = np.ones_like(f)
    if lo:
        g *= 1 / (1 + (lo / f) ** slope)
    if hi:
        g *= 1 / (1 + (f / hi) ** slope)
    return np.fft.irfft(X * g, len(x))


def expdecay(length, tau, attack=0.0005):
    t = np.arange(length) / SR
    e = np.exp(-t / tau)
    a = max(1, n(attack))
    e[:a] *= np.linspace(0, 1, a)
    return e


def place(x, at, total):
    out = np.zeros(n(total))
    s = n(at)
    m = min(len(x), len(out) - s)
    if m > 0:
        out[s:s + m] += x[:m]
    return out


def mix(*parts):
    L = max(len(p) for p in parts)
    out = np.zeros(L)
    for p in parts:
        out[:len(p)] += p
    return out


def convolve(x, ir):
    L = len(x) + len(ir) - 1
    N = 1 << (L - 1).bit_length()
    return np.fft.irfft(np.fft.rfft(x, N) * np.fft.rfft(ir, N), N)[:L]


def reverb(x, seconds, damp_hz, wet, predelay=0.01):
    """Outdoor-ish reverb: decaying noise impulse that gets darker over time."""
    L = n(seconds)
    ir = rng.standard_normal(L) * np.exp(-np.arange(L) / SR / (seconds / 6.5))
    # darker tail: blend a bright and a dark version along the tail
    dark = fft_filter(ir, hi=damp_hz * 0.35)
    bright = fft_filter(ir, hi=damp_hz)
    k = np.linspace(0, 1, L) ** 0.6
    ir = bright * (1 - k) + dark * k
    ir = np.concatenate([np.zeros(n(predelay)), ir])
    ir /= np.sqrt(np.sum(ir ** 2)) + 1e-9
    return mix(x, convolve(x, ir) * wet)


def sat(x, drive):
    return np.tanh(x * drive) / np.tanh(drive)


def normalize(x, peak=0.95):
    return x / (np.max(np.abs(x)) + 1e-9) * peak


def fade_out(x, sec=0.05):
    k = min(len(x), n(sec))
    x[-k:] *= np.linspace(1, 0, k)
    return x


def save(out, name, x, peak=0.95):
    x = fade_out(normalize(x, peak))
    data = (np.clip(x, -1, 1) * 32767).astype(np.int16)
    with wave.open(os.path.join(out, name + ".wav"), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(data.tobytes())
    print(f"  {name}.wav  {len(x) / SR:.2f}s")


# ----------------------------------------------------------------- sounds
def gunshot(boom_hz=55, crack=1.0, body_tau=0.06, drive=3.0, tail=1.6, echo_at=0.22, echo_gain=0.35, damp=5000):
    total = 0.5
    # 1) supersonic crack / muzzle blast transient: very short, bright
    c = fft_filter(noise(0.02), lo=1500) * expdecay(n(0.02), 0.0025, 0.0001) * 2.2 * crack
    # 2) blast body: broadband noise burst, mids heavy
    b = fft_filter(noise(total), lo=120, hi=4500) * expdecay(n(total), body_tau, 0.0003)
    # 3) low boom with falling pitch (the "chest punch")
    t = np.arange(n(total)) / SR
    freq = boom_hz * (1 + 2.5 * np.exp(-t / 0.015))
    boom = np.sin(2 * np.pi * np.cumsum(freq) / SR) * expdecay(n(total), 0.07, 0.0005) * 1.4
    # 4) mechanical action click a few ms later (bolt cycling)
    act = place(fft_filter(noise(0.01), lo=2500) * expdecay(n(0.01), 0.002) * 0.25, 0.035, total)
    dry = sat(mix(c, b, boom, act), drive)
    # 5) slap-back from buildings + open-air reverb tail
    slap = place(fft_filter(dry, lo=200, hi=2500) * echo_gain, echo_at, total + echo_at)
    wet = reverb(mix(dry, slap), tail, damp, 0.55)
    return wet


def suppressed_pistol():
    total = 0.35
    t = np.arange(n(total)) / SR
    # dull pressure "thwp": low-passed noise + soft low thump
    thwp = fft_filter(noise(total), lo=80, hi=1100) * expdecay(n(total), 0.018, 0.0008)
    thump = np.sin(2 * np.pi * 90 * t) * expdecay(n(total), 0.03, 0.001) * 0.6
    # slide slamming back and forward (metal clacks)
    clack1 = place(fft_filter(noise(0.012), lo=1800, hi=9000) * expdecay(n(0.012), 0.002) * 0.55, 0.012, total)
    clack2 = place(fft_filter(noise(0.015), lo=1500, hi=8000) * expdecay(n(0.015), 0.003) * 0.45, 0.06, total)
    ring = place(np.sin(2 * np.pi * 3100 * t[:n(0.08)]) * expdecay(n(0.08), 0.015) * 0.08, 0.06, total)
    return reverb(sat(mix(thwp, thump, clack1, clack2, ring), 1.5), 0.5, 4000, 0.25)


def metal_click(dur=0.02, lo=1500, hi=9000, tau=0.003, ring_hz=None, gain=1.0):
    x = fft_filter(noise(dur), lo=lo, hi=hi) * expdecay(n(dur), tau)
    if ring_hz:
        t = np.arange(n(dur)) / SR
        x += np.sin(2 * np.pi * ring_hz * t) * expdecay(n(dur), tau * 2) * 0.3
    return x * gain


def rustle(dur, lo=600, hi=5000, gain=0.2):
    e = np.sin(np.linspace(0, np.pi, n(dur))) ** 2
    return fft_filter(noise(dur), lo=lo, hi=hi) * e * gain


def reload_sound():
    total = 2.0
    parts = [
        place(metal_click(0.03, 1200, 7000, 0.005, 2200, 0.9), 0.10, total),  # mag release
        place(rustle(0.25, 400, 3000, 0.15), 0.14, total),                      # mag slides out
        place(rustle(0.30, 300, 2500, 0.12), 0.55, total),                      # hand to pouch
        place(metal_click(0.02, 900, 5000, 0.004, 1600, 0.6), 0.95, total),    # mag touches well
        place(metal_click(0.035, 1000, 8000, 0.006, 2600, 1.2), 1.02, total),  # mag seats (click)
        place(metal_click(0.03, 1500, 9000, 0.004, 3200, 0.9), 1.45, total),   # charging handle back
        place(metal_click(0.04, 1200, 9000, 0.006, 2800, 1.3), 1.58, total),   # bolt slams forward
    ]
    return reverb(mix(*parts), 0.35, 5000, 0.18)


def switch_sound():
    total = 0.6
    return reverb(mix(place(rustle(0.35, 300, 3500, 0.35), 0.0, total),
                      place(metal_click(0.03, 1000, 7000, 0.005, 1900, 1.0), 0.33, total),
                      place(metal_click(0.02, 1500, 9000, 0.003, 3000, 0.6), 0.40, total)), 0.3, 5000, 0.15)


def dry_fire():
    return reverb(metal_click(0.03, 1500, 10000, 0.003, 3400, 1.0), 0.2, 6000, 0.1)


def footstep(variant):
    total = 0.32
    r = np.random.default_rng(100 + variant)
    t = np.arange(n(0.08)) / SR
    heel_hz = 70 + variant * 6
    heel = (fft_filter(r.standard_normal(n(0.08)), lo=40, hi=500) * 0.8
            + np.sin(2 * np.pi * heel_hz * t) * 0.6) * expdecay(n(0.08), 0.014, 0.001)
    toe = fft_filter(r.standard_normal(n(0.06)), lo=60, hi=800) * expdecay(n(0.06), 0.01, 0.001) * 0.5
    # gravel / dirt grains: many tiny random clicks around the impact
    grains = np.zeros(n(total))
    for _ in range(45):
        at = abs(r.normal(0.06, 0.035))
        g = fft_filter(r.standard_normal(n(0.004)), lo=1500, hi=7000) * expdecay(n(0.004), 0.0008) * r.uniform(0.05, 0.25)
        grains += place(g, min(at, total - 0.01), total)
    cloth = rustle(0.12, 800, 4000, 0.04)
    x = mix(place(heel, 0.0, total), place(toe, 0.055 + variant * 0.006, total), grains, place(cloth, 0.0, total))
    return reverb(x, 0.25, 4000, 0.08)


def helicopter_loop(seconds=4.0, blade_hz=5.0):
    """Seamless loop: blade 'whop' pulses + turbine whine + rotor wash noise."""
    L = n(seconds)
    t = np.arange(L) / SR
    # blade slaps: periodic low thumps (blade_hz must divide evenly into the loop length)
    phase = (t * blade_hz) % 1.0
    pulse = np.exp(-phase / 0.06)
    thump = fft_filter(rng.standard_normal(L), lo=30, hi=260) * pulse * 1.6
    thump += np.sin(2 * np.pi * 38 * t) * pulse * 0.8
    wash = fft_filter(rng.standard_normal(L), lo=150, hi=2500) * (0.25 + 0.15 * pulse)
    whine = (np.sin(2 * np.pi * 1850 * t) * 0.05 + np.sin(2 * np.pi * 3700 * t) * 0.02)
    x = sat(thump + wash + whine, 1.4)
    # make the loop seamless: cross-fade the end into the start
    k = n(0.2)
    x[:k] = x[:k] * np.linspace(0, 1, k) + x[-k:] * np.linspace(1, 0, k)
    return x[:-k]


def main(out):
    os.makedirs(out, exist_ok=True)
    print("[Veilstrike] sounds v2 ->", out)
    save(out, "Rifle_Shot", gunshot())
    save(out, "Guard_Shot", gunshot(boom_hz=60, crack=0.8, body_tau=0.07, drive=2.5, tail=2.0,
                                    echo_at=0.3, echo_gain=0.45, damp=3500))   # heard from a distance: darker
    save(out, "Pistol_Suppressed", suppressed_pistol())
    save(out, "Dry_Fire", dry_fire())
    save(out, "Reload", reload_sound())
    save(out, "Weapon_Switch", switch_sound())
    for i in range(4):
        save(out, f"Footstep_{i + 1}", footstep(i), peak=0.9)
    x = normalize(helicopter_loop(), 0.9)   # no fade-out: it loops
    data = (np.clip(x, -1, 1) * 32767).astype(np.int16)
    with wave.open(os.path.join(out, "Helicopter_Loop.wav"), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes(data.tobytes())
    print(f"  Helicopter_Loop.wav  {len(x) / SR:.2f}s")


if __name__ == "__main__":
    main(sys.argv[1] if len(sys.argv) > 1 else "out")
