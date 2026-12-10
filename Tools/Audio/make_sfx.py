"""
Veilstrike - procedural sound effects, v3 (no downloads, all original).

    python make_sfx.py <output_dir>

Writes 16-bit mono 44.1 kHz WAVs. Techniques: band-limited noise bursts, pitch-dropping body
"boom", tanh saturation, synthetic outdoor reverb (convolution with a decaying noise impulse)
and a slap-back echo. Footsteps are heel + toe hits with gravel grains.
Swap any file for a real recording later - keep the same name. The gunshots already are: see import_firearm_sfx.py.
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


# Gunshots now come from real CC0 recordings (import_firearm_sfx.py). Pass --synth-shots to write the
# procedural versions over them anyway.
REAL_SHOTS = {"Rifle_Shot", "Guard_Shot", "Carbine_Shot", "SMG_Shot", "Shotgun_Shot", "Sniper_Shot", "Pistol_Suppressed"}


def save(out, name, x, peak=0.95):
    if name in REAL_SHOTS and "--synth-shots" not in sys.argv:
        print(f"  {name}.wav  skipped (real recording)")
        return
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


# ================================================================= v3: realistic weapons, impacts, voice
#
# Based on gunshot acoustics: a supersonic bullet makes an N-wave "crack" (well under 1 ms), the muzzle
# blast is a Friedlander-shaped pressure pulse (positive phase 1-3 ms) followed by a turbulent noise body,
# the ground adds a reflection a few ms later, and buildings / trees add echoes. Rifle calibres
# (7.62 mm) have a deep heavy blast; 9 mm pistols / SMGs are snappier and higher. A suppressor
# removes most of the blast but not the mechanical noise of the action, which becomes the main sound.
# A shot heard from downrange arrives as "crack - thump": the bullet's crack first, the blast later.

def friedlander(T, b=1.6, length=0.03):
    t = np.arange(n(length)) / SR
    return (1 - t / T) * np.exp(-b * t / T)


def n_wave(ms=0.35, gain=1.0):
    L = max(4, n(ms / 1000.0))
    w = np.linspace(1, -1, L) * gain
    return fft_filter(np.concatenate([w, np.zeros(n(0.004))]), lo=900)


def ring(freqs, dur, tau, gain=1.0, rnd=None):
    """Struck metal: a few inharmonic decaying partials plus a click."""
    r = rnd or rng
    t = np.arange(n(dur)) / SR
    x = np.zeros(n(dur))
    for i, f in enumerate(freqs):
        x += np.sin(2 * np.pi * f * (1 + r.uniform(-0.01, 0.01)) * t + r.uniform(0, 6.28)) * np.exp(-t / (tau / (1 + i * 0.4))) / (1 + i * 0.6)
    click = fft_filter(r.standard_normal(n(dur)), lo=2000) * expdecay(n(dur), 0.0012, 0.00005)
    return (x * 0.6 + click) * gain


def clank(heavy=1.0, gain=1.0):
    """Bolt / carrier slamming: low metal body + bright click."""
    base = 900 / heavy
    return ring([base, base * 1.63, base * 2.71, base * 4.1], 0.08, 0.012 * heavy, gain)


def casings(count, start, total, tone=1.0):
    """Brass hitting the ground: bright bouncing pings."""
    out = np.zeros(n(total))
    r = np.random.default_rng(int(start * 1000) + count)
    for c in range(count):
        at = start + c * r.uniform(0.05, 0.12)
        for bounce in range(3):
            if at >= total - 0.05:
                break
            f = r.uniform(4200, 6800) * tone
            out += place(ring([f, f * 1.48, f * 2.1], 0.05, 0.008, 0.12 / (1 + bounce)), at, total)
            at += 0.06 / (1 + bounce * 0.7)
    return out


def environment(dry, tail=2.2, slaps=((0.16, 0.22, 2600), (0.29, 0.14, 1800), (0.47, 0.09, 1200)), wet=0.3, damp=4500):
    """Camp outdoors: discrete echoes off buildings and the treeline (each darker), then a rolling tail."""
    total = len(dry) / SR + max(s[0] for s in slaps) + 0.05
    parts = [dry]
    for at, g, hi in slaps:
        parts.append(place(fft_filter(dry, lo=120, hi=hi) * g, at, total))
    return reverb(mix(*parts), tail, damp, wet)


def gun(blast_T=0.0022, body_hz=(110, 3800), body_tau=0.02, boom_hz=48, boom_gain=1.4, crack=1.0,
        drive=1.8, action=None, total=0.6, boom_tau=0.03):
    """Dry shot heard from the shooter's position (crack and blast arrive together)."""
    blast = place(friedlander(blast_T) * 2.0, 0.0, total)
    body = fft_filter(noise(total), lo=body_hz[0], hi=body_hz[1]) * expdecay(n(total), body_tau, 0.0002)
    t = np.arange(n(total)) / SR
    freq = boom_hz * (1 + 3.0 * np.exp(-t / 0.012))
    boom = np.sin(2 * np.pi * np.cumsum(freq) / SR) * expdecay(n(total), boom_tau, 0.0004) * boom_gain
    cr = place(n_wave(0.4, 1.6 * crack), 0.0005, total) if crack > 0 else np.zeros(n(total))
    x = mix(blast, body, boom, cr)
    # ground reflection ~2.5 ms later, slightly darker
    x = mix(x, place(fft_filter(x, hi=3000) * 0.45, 0.0025, total))
    x = sat(x, drive)
    if action is not None:
        x = mix(x, action)
    return x


def ak_shot():
    total = 0.6
    act = mix(place(clank(1.4, 0.35), 0.028, total), place(clank(1.25, 0.28), 0.062, total))  # heavy carrier back / forward
    x = gun(blast_T=0.0026, body_hz=(90, 3600), body_tau=0.03, boom_hz=46, boom_gain=1.5, crack=1.0, drive=2.0, action=act, boom_tau=0.04)
    x = mix(x, casings(1, 0.32, 0.6, 0.95))
    return environment(x, tail=2.4)


def smg_shot():
    total = 0.45
    act = place(clank(0.85, 0.3), 0.02, total)   # light open bolt
    x = gun(blast_T=0.0014, body_hz=(220, 5200), body_tau=0.016, boom_hz=70, boom_gain=0.7, crack=0.5, drive=1.7,
            action=act, total=total, boom_tau=0.022)
    x = mix(x, casings(1, 0.25, 0.45, 1.15))
    return environment(x, tail=1.6, wet=0.25)


def sniper_shot():
    total = 1.6
    x = gun(blast_T=0.0034, body_hz=(70, 3400), body_tau=0.04, boom_hz=40, boom_gain=1.8, crack=1.4, drive=2.2, total=total, boom_tau=0.055)
    # bolt-action cycle after the recoil settles: lift, pull back (case ejects), push, lock
    bolt = mix(place(clank(1.1, 0.22), 0.72, total), place(rustle(0.12, 1500, 7000, 0.12), 0.76, total),
               place(clank(1.2, 0.3), 0.88, total), place(casings(1, 0.95, total, 0.85), 0.0, total),
               place(clank(1.0, 0.25), 1.08, total), place(clank(1.3, 0.35), 1.2, total))
    x = mix(x, bolt)
    return environment(x, tail=3.2, slaps=((0.2, 0.28, 2400), (0.38, 0.2, 1600), (0.62, 0.14, 1100), (0.95, 0.09, 800)), wet=0.4)


def suppressed_pistol_v3():
    total = 0.45
    t = np.arange(n(total)) / SR
    # subsonic 9 mm through a can: dull "thup" (no crack), a little hiss from the baffles
    thup = fft_filter(noise(total), lo=90, hi=1400) * expdecay(n(total), 0.016, 0.0006) * 1.1
    thump = np.sin(2 * np.pi * 120 * t) * expdecay(n(total), 0.025, 0.0008) * 0.7
    hiss = fft_filter(noise(total), lo=2500, hi=7000) * expdecay(n(total), 0.03, 0.002) * 0.06
    # the slide is now the loudest part: back, then slamming forward into battery
    slide = mix(place(fft_filter(ring([1700, 2800, 4300], 0.05, 0.005, 0.35), hi=5000), 0.011, total),
                place(fft_filter(ring([1400, 2300, 3700], 0.06, 0.007, 0.45), hi=5000), 0.052, total))
    x = mix(sat(mix(thup, thump, hiss), 1.4), slide, casings(1, 0.22, total, 1.2))
    return reverb(x, 0.6, 4500, 0.22)


def guard_shot():
    """Enemy AK firing at you from ~35 m: the bullet's crack passes you first, the blast arrives ~0.1 s later,
    darker after travelling, then the camp echoes."""
    total = 0.9
    crack = place(n_wave(0.45, 2.2), 0.0, total)
    crack = mix(crack, place(fft_filter(noise(0.04), lo=2500) * expdecay(n(0.04), 0.004) * 0.5, 0.0, total))
    far = gun(blast_T=0.003, body_hz=(80, 1800), body_tau=0.035, boom_hz=45, boom_gain=1.4, crack=0.0, drive=1.8, total=0.6, boom_tau=0.045)
    x = mix(crack, place(fft_filter(far, hi=2200) * 0.9, 0.1, total))
    return environment(x, tail=2.6, slaps=((0.25, 0.3, 1800), (0.45, 0.2, 1300), (0.7, 0.13, 900)), wet=0.45, damp=3200)


def bullet_whiz():
    """Near miss: crack + short Doppler whistle."""
    total = 0.35
    t = np.arange(n(0.25)) / SR
    f = 2600 * np.exp(-t / 0.12) + 700
    whistle = np.sin(2 * np.pi * np.cumsum(f) / SR) * np.sin(np.linspace(0, np.pi, len(t))) ** 2 * 0.25
    air = fft_filter(noise(0.25), lo=1500, hi=6000) * np.sin(np.linspace(0, np.pi, len(t))) ** 3 * 0.4
    return reverb(mix(place(n_wave(0.35, 1.6), 0, total), place(whistle + air, 0.005, total)), 0.4, 5000, 0.2)


def impact_dirt():
    total = 0.3
    thud = fft_filter(noise(total), lo=60, hi=900) * expdecay(n(total), 0.02, 0.0003)
    spray = mix(*[place(fft_filter(noise(0.01), lo=1500, hi=6000) * expdecay(n(0.01), 0.002) * rng.uniform(0.05, 0.2),
                        abs(rng.normal(0.03, 0.03)), total) for _ in range(25)])
    return reverb(mix(thud, spray), 0.3, 4000, 0.15)


def impact_metal():
    total = 0.5
    return reverb(mix(ring([1650, 2730, 4320, 6100], 0.4, 0.09, 1.0), fft_filter(noise(0.02), lo=2500) * expdecay(n(0.02), 0.002)),
                  0.4, 6000, 0.2)


def hit_flesh():
    """Bullet into a body: wet low slap. Also the hit-marker sound for the shooter."""
    total = 0.25
    t = np.arange(n(total)) / SR
    slap = fft_filter(noise(total), lo=120, hi=2200) * expdecay(n(total), 0.012, 0.0002)
    body = np.sin(2 * np.pi * 95 * t) * expdecay(n(total), 0.03, 0.0005) * 0.8
    squish = fft_filter(noise(total), lo=400, hi=1500) * expdecay(n(total), 0.05, 0.004) * 0.25
    return reverb(sat(mix(slap, body, squish), 1.8), 0.2, 3000, 0.1)


def body_fall():
    total = 0.9
    parts = []
    for at, g in ((0.0, 1.0), (0.14, 0.6), (0.32, 0.35)):
        thud = fft_filter(noise(0.25), lo=40, hi=600) * expdecay(n(0.25), 0.04, 0.002) * g
        parts.append(place(thud, at, total))
    parts.append(place(rustle(0.5, 400, 4000, 0.12), 0.0, total))
    parts.append(place(clank(1.3, 0.25), 0.2, total))   # the rifle hitting the ground
    return reverb(mix(*parts), 0.35, 3500, 0.15)


# ----------------------------------------------------------------- reloads (match each weapon's reload time)
def reload_pistol():                     # 1.6 s
    total = 1.6
    return reverb(mix(
        place(ring([2600, 4100], 0.04, 0.006, 0.7), 0.08, total),           # mag release button
        place(rustle(0.18, 600, 4000, 0.14), 0.12, total),                   # mag drops out
        place(fft_filter(noise(0.06), lo=200, hi=2500) * expdecay(n(0.06), 0.01) * 0.25, 0.45, total),  # mag hits ground
        place(rustle(0.25, 400, 3000, 0.12), 0.55, total),                   # new mag from pouch
        place(ring([2100, 3500, 5400], 0.05, 0.007, 1.0), 1.05, total),     # mag seats
        place(ring([2500, 4000, 6200], 0.05, 0.006, 0.9), 1.32, total),     # slide release
        place(ring([1900, 3200, 5000], 0.06, 0.008, 1.1), 1.36, total),     # slide forward
    ), 0.3, 5000, 0.15)


def reload_rifle():                      # 2.4 s - rock the curved mag out, rock the new one in, rack the handle
    total = 2.4
    return reverb(mix(
        place(clank(1.2, 0.5), 0.12, total),                                 # paddle / mag rocked out
        place(rustle(0.3, 400, 3000, 0.16), 0.16, total),
        place(rustle(0.35, 300, 2500, 0.12), 0.7, total),                    # hand to pouch
        place(clank(1.3, 0.45), 1.25, total),                                # front lug hooks in
        place(ring([1500, 2400, 3900], 0.07, 0.01, 1.1), 1.38, total),      # rocked back - click
        place(clank(1.2, 0.7), 1.86, total),                                 # charging handle back
        place(clank(1.4, 0.9), 1.98, total),                                 # carrier slams forward
    ), 0.35, 5000, 0.18)


def reload_smg():                        # 2.0 s
    total = 2.0
    return reverb(mix(
        place(ring([2300, 3700], 0.04, 0.006, 0.8), 0.1, total),
        place(rustle(0.25, 500, 3500, 0.15), 0.13, total),
        place(rustle(0.3, 400, 3000, 0.12), 0.55, total),
        place(ring([1800, 3000, 4700], 0.06, 0.008, 1.0), 1.05, total),
        place(clank(0.9, 0.6), 1.5, total),                                  # cocking handle back
        place(clank(1.0, 0.8), 1.6, total),                                  # bolt forward
    ), 0.3, 5000, 0.16)


def reload_sniper():                     # 3.0 s - bolt open, five rounds pressed in, bolt closed
    total = 3.0
    parts = [place(clank(1.1, 0.5), 0.1, total), place(clank(1.2, 0.5), 0.25, total)]
    for i in range(5):
        parts.append(place(ring([3200, 5100], 0.03, 0.004, 0.45), 0.7 + i * 0.32, total))
        parts.append(place(rustle(0.08, 1500, 6000, 0.06), 0.66 + i * 0.32, total))
    parts += [place(clank(1.2, 0.6), 2.45, total), place(clank(1.3, 0.8), 2.62, total)]
    return reverb(mix(*parts), 0.3, 5000, 0.15)


# ----------------------------------------------------------------- voice (formant synthesis, no recordings)
VOWELS = {  # F1, F2, F3 (Hz) and bandwidths, adult male
    "uh": ((620, 1200, 2550), (80, 90, 120)),
    "ah": ((750, 1150, 2600), (90, 100, 130)),
    "eh": ((530, 1840, 2480), (70, 100, 120)),
    "oh": ((500, 900, 2450), (80, 90, 120)),
    "hm": ((280, 900, 2200), (60, 120, 150)),
}


def glottal(f0_curve, breath=0.15, rnd=None):
    """Pulse train following the pitch curve, with jitter / shimmer and breath noise."""
    r = rnd or rng
    L = len(f0_curve)
    jitter = 1 + np.cumsum(r.normal(0, 0.002, L)) * 0.0
    f = f0_curve * (1 + r.normal(0, 0.01, L))
    phase = np.cumsum(f / SR) % 1.0
    # Rosenberg-like pulse: rising half sine then quick close
    pulse = np.where(phase < 0.6, 0.5 - 0.5 * np.cos(np.pi * phase / 0.6), np.cos(np.pi * (phase - 0.6) / 0.8))
    pulse = np.diff(np.concatenate([[0], pulse]))          # derivative = radiated flow
    shimmer = 1 + 0.08 * np.sin(np.cumsum(r.uniform(0.5, 3, L)) / SR * 2 * np.pi)
    src = pulse * shimmer * 30
    src = fft_filter(src, hi=2500, slope=2)            # natural -12 dB/oct voice tilt
    src /= np.max(np.abs(src)) + 1e-9
    return src + fft_filter(r.standard_normal(L), lo=600, hi=4500) * breath * 0.25


def formants(x, vowel_a, vowel_b=None):
    """Time-varying formant filter (STFT, envelope gliding from vowel_a to vowel_b)."""
    va, vb = VOWELS[vowel_a], VOWELS[vowel_b or vowel_a]
    N, H = 1024, 256
    win = np.hanning(N)
    pad = np.concatenate([np.zeros(N), x, np.zeros(N)])
    out = np.zeros(len(pad))
    f = np.fft.rfftfreq(N, 1 / SR)
    frames = (len(pad) - N) // H
    for i in range(frames):
        k = min(1.0, i / max(1, frames - 1))
        env = np.zeros_like(f) + 0.04 + 0.5 / (1 + ((f - 150) / 80) ** 2)   # floor + chest / fundamental region
        for (fa, ba), (fb, bb) in zip(zip(*va), zip(*vb)):
            fc = fa + (fb - fa) * k
            bw = ba + (bb - ba) * k
            env += 1.0 / (1 + ((f - fc) / (bw / 2)) ** 2)
        env *= 1 / (1 + (f / 4500) ** 4)
        seg = pad[i * H:i * H + N] * win
        out[i * H:i * H + N] += np.fft.irfft(np.fft.rfft(seg) * env, N) * win
    return out[N:N + len(x)]


def voice(dur, f0_start, f0_end, vowel_a, vowel_b=None, breath=0.2, attack=0.02, release=0.12, seed=0, rasp=0.0):
    r = np.random.default_rng(seed)
    L = n(dur)
    t = np.linspace(0, 1, L)
    f0 = f0_start + (f0_end - f0_start) * t ** 0.7
    src = glottal(f0, breath, r)
    if rasp:   # strained voice: rough amplitude modulation
        src *= 1 + rasp * fft_filter(r.standard_normal(L), lo=30, hi=90)
    v = formants(src, vowel_a, vowel_b)
    env = np.ones(L)
    a, rl = n(attack), n(release)
    env[:a] = np.linspace(0, 1, a)
    env[-rl:] *= np.linspace(1, 0, rl) ** 1.5
    return v * env


def breath_in(dur, gain=0.3, seed=0):
    r = np.random.default_rng(seed)
    e = np.sin(np.linspace(0, np.pi, n(dur))) ** 2
    return fft_filter(r.standard_normal(n(dur)), lo=900, hi=5500) * e * gain


def pain(i):
    """Short grunt when hit - four variants so repeated hits don't sound the same."""
    specs = [(0.22, 150, 105, "uh", None, 0.6), (0.18, 170, 120, "ah", "uh", 0.8),
             (0.28, 140, 95, "hm", "uh", 0.5), (0.2, 185, 115, "eh", "uh", 0.9)]
    dur, a, b, va, vb, rasp = specs[i]
    x = voice(dur, a, b, va, vb, breath=0.25, attack=0.008, release=0.1, seed=40 + i, rasp=rasp)
    x = mix(place(breath_in(0.08, 0.2, 60 + i), 0.0, dur + 0.15), place(x, 0.04, dur + 0.15))
    return reverb(sat(x / (np.max(np.abs(x)) + 1e-9), 1.6), 0.25, 4000, 0.08)


def death(i):
    """Dying: strained cry falling into a groan and last breath."""
    if i == 0:
        x = mix(voice(0.55, 190, 95, "ah", "oh", breath=0.3, attack=0.01, release=0.3, seed=70, rasp=0.9),
                place(voice(0.5, 105, 80, "uh", "hm", breath=0.4, attack=0.05, release=0.35, seed=71, rasp=0.4) * 0.6, 0.5, 1.3),
                place(breath_in(0.4, 0.12, 72), 0.95, 1.4))
    else:
        x = mix(voice(0.3, 175, 130, "eh", "ah", breath=0.25, attack=0.008, release=0.15, seed=73, rasp=1.0),
                place(voice(0.6, 120, 78, "ah", "uh", breath=0.45, attack=0.04, release=0.4, seed=74, rasp=0.6) * 0.7, 0.28, 1.0))
    return reverb(sat(x / (np.max(np.abs(x)) + 1e-9), 1.5), 0.4, 3500, 0.12)


def heartbeat():
    """Low-health heartbeat (lub-dub), one beat, loops at ~80 bpm."""
    total = 0.75
    t = np.arange(n(0.12)) / SR
    def beat(hz, g):
        return np.sin(2 * np.pi * hz * t) * expdecay(n(0.12), 0.03, 0.006) * g
    return mix(place(beat(52, 1.0), 0.0, total), place(beat(46, 0.7), 0.16, total))


def heavy_breath():
    """Out-of-breath loop for low health."""
    total = 2.4
    parts = []
    for k in range(2):
        parts.append(place(breath_in(0.45, 0.22, 80 + k), k * 1.2, total))
        parts.append(place(fft_filter(rng.standard_normal(n(0.55)), lo=400, hi=3000) * np.sin(np.linspace(0, np.pi, n(0.55))) ** 2 * 0.18,
                           k * 1.2 + 0.5, total))
    return mix(*parts)


def guard_shout(i):
    """Wordless alarm shout ("Hey!" / "Hah!") - no real language, works everywhere."""
    if i == 0:
        x = mix(place(breath_in(0.06, 0.3, 90), 0.0, 0.6), place(voice(0.38, 210, 160, "eh", "eh", breath=0.2, attack=0.02, release=0.12, seed=91, rasp=0.3), 0.05, 0.6))
    else:
        x = mix(place(breath_in(0.05, 0.3, 92), 0.0, 0.6), place(voice(0.32, 230, 150, "ah", "ah", breath=0.2, attack=0.015, release=0.1, seed=93, rasp=0.3), 0.04, 0.6))
    return reverb(sat(x / (np.max(np.abs(x)) + 1e-9), 1.8), 1.0, 3500, 0.35)


def shotgun_shot():
    """12 gauge: biggest, widest blast of the set (short barrel, heavy charge), low boom, then the pump racked."""
    total = 1.0
    x = gun(blast_T=0.0035, body_hz=(60, 3000), body_tau=0.035, boom_hz=42, boom_gain=2.0, crack=0.0, drive=2.4,
            total=total, boom_tau=0.05)
    pump = mix(place(clank(1.3, 0.45), 0.42, total), place(rustle(0.1, 800, 4000, 0.15), 0.44, total),
               place(fft_filter(ring([1100, 1900, 3000], 0.07, 0.01, 0.3), hi=6000), 0.5, total),   # empty hull out
               place(clank(1.4, 0.6), 0.6, total))
    x = mix(x, pump)
    return environment(x, tail=2.4)


def carbine_shot():
    """5.56: sharper and higher than the 7.62 rifle - strong supersonic crack, lighter boom, buffer 'sproing'."""
    total = 0.55
    act = mix(place(clank(0.95, 0.25), 0.025, total),
              place(ring([2900, 4700], 0.12, 0.03, 0.05), 0.03, total))   # buffer spring ring
    x = gun(blast_T=0.0018, body_hz=(150, 5000), body_tau=0.022, boom_hz=58, boom_gain=1.0, crack=1.3, drive=2.0,
            action=act, total=total, boom_tau=0.03)
    x = mix(x, casings(1, 0.3, total, 1.05))
    return environment(x, tail=2.2)


def reload_shotgun():                    # 3.2 s - shells pushed into the tube, then pump
    total = 3.2
    parts = []
    for i in range(5):
        at = 0.25 + i * 0.42
        parts.append(place(rustle(0.12, 600, 4000, 0.1), at - 0.1, total))
        parts.append(place(fft_filter(ring([1500, 2600], 0.05, 0.008, 0.6), hi=6000), at, total))
        parts.append(place(clank(1.1, 0.25), at + 0.06, total))
    parts += [place(clank(1.3, 0.6), 2.65, total), place(clank(1.4, 0.8), 2.85, total)]
    return reverb(mix(*parts), 0.3, 5000, 0.15)


def river_loop(seconds=10.0, seed=7):
    """Flowing river: low rumble + mid 'babble' (noise in moving bands) + small droplet ticks. Seamless loop."""
    rng = np.random.default_rng(seed)
    n, xf = int(seconds * SR), int(1.0 * SR)
    total = n + xf
    t = np.arange(total) / SR
    rumble = fft_filter(rng.standard_normal(total), lo=40, hi=300) * 0.9
    babble = np.zeros(total)
    for k, (lo, hi) in enumerate(((300, 900), (700, 1800), (1500, 3500))):
        band = fft_filter(rng.standard_normal(total), lo=lo, hi=hi)
        wob = 0.55 + 0.45 * np.sin(2 * np.pi * (0.13 + 0.07 * k) * t + k) * np.sin(2 * np.pi * (0.71 + 0.3 * k) * t)
        babble += band * wob * (0.8 - 0.2 * k)
    drops = np.zeros(total)
    for _ in range(int(seconds * 9)):
        at = rng.integers(0, total - 2000)
        f = rng.uniform(900, 2600)
        L = 1600
        tt = np.arange(L) / SR
        drops[at:at + L] += np.sin(2 * np.pi * f * tt * (1 + 3 * tt)) * np.exp(-tt * 60) * rng.uniform(0.05, 0.2)
    x = rumble + babble * 0.6 + drops
    # crossfade the extra second onto the start so the end flows into the beginning
    fade = np.linspace(0, 1, xf)
    out = x[:n].copy()
    out[:xf] = x[:xf] * fade + x[n:n + xf] * (1 - fade)
    return out


def save_loop(out, name, x, peak=0.7):
    x = x / (np.max(np.abs(x)) + 1e-9) * peak
    data = (np.clip(x, -1, 1) * 32767).astype(np.int16)
    with wave.open(os.path.join(out, name + ".wav"), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(data.tobytes())
    print(f"  {name}.wav  {len(x) / SR:.2f}s (loop)")


def _tone(freq, dur, kind="sine", decay=0.0):
    t = np.arange(int(dur * SR)) / SR
    x = np.sin(2 * np.pi * freq * t) if kind == "sine" else np.sign(np.sin(2 * np.pi * freq * t)) * 0.6
    env = np.minimum(1, t / 0.004) * np.minimum(1, (dur - t) / 0.01)
    if decay: env *= np.exp(-t * decay)
    return x * env


def radio_squelch():
    """Push-to-talk: click, a burst of band-limited static, short tail."""
    rng = np.random.default_rng(3)
    n = int(0.32 * SR)
    t = np.arange(n) / SR
    noise = fft_filter(rng.standard_normal(n), lo=600, hi=3200) * np.exp(-t * 9) * 0.8
    click = np.zeros(n); click[:120] = np.hanning(240)[:120] * 1.0
    beep = np.zeros(n); tb = _tone(1000, 0.06) * 0.25; beep[:len(tb)] = tb
    return noise + click + beep


def keypad_beep():
    return _tone(1450, 0.09) * 0.8 + _tone(2900, 0.09) * 0.15


def access_granted():
    return np.concatenate([_tone(880, 0.12), np.zeros(int(0.03 * SR)), _tone(1320, 0.22, decay=6)])


def access_denied():
    b = _tone(180, 0.22, "square")
    return np.concatenate([b, np.zeros(int(0.06 * SR)), b])


def gate_motor():
    """Electric gate: relay clunk, 3 s motor hum with chain rattle, stop clunk."""
    rng = np.random.default_rng(5)
    total = 3.4
    n = int(total * SR)
    t = np.arange(n) / SR
    hum = (np.sin(2 * np.pi * 100 * t) * 0.5 + np.sin(2 * np.pi * 200 * t) * 0.25 + np.sin(2 * np.pi * 300 * t) * 0.1)
    run = np.clip((t - 0.15) / 0.2, 0, 1) * np.clip((3.1 - t) / 0.2, 0, 1)
    rattle = fft_filter(rng.standard_normal(n), lo=1500, hi=6000) * (0.5 + 0.5 * np.sin(2 * np.pi * 14 * t) ** 2) * 0.25
    x = (hum + rattle) * run
    x = mix(x, place(clank(0.9, 0.6), 0.02, total), place(clank(1.1, 0.7), 3.12, total))
    return reverb(x, 0.4, 4000, 0.15)


def data_chatter(seconds=3.0):
    """Computer working: fast random beeps and drive ticks, loops."""
    rng = np.random.default_rng(9)
    n = int(seconds * SR)
    x = np.zeros(n)
    at = 0
    while at < n - 3000:
        f = rng.choice([1200, 1600, 2000, 2400, 3000])
        L = int(rng.uniform(0.02, 0.06) * SR)
        tn = _tone(f, L / SR) * 0.35
        x[at:at + len(tn)] += tn
        at += L + int(rng.uniform(0.01, 0.05) * SR)
    ticks = fft_filter(rng.standard_normal(n), lo=3000, hi=8000) * (rng.random(n) < 0.002) * 3
    return x + ticks


def main_v3(out):
    os.makedirs(out, exist_ok=True)
    print("[Veilstrike] sounds v3 ->", out)
    save(out, "Rifle_Shot", ak_shot())
    save(out, "SMG_Shot", smg_shot())
    save(out, "Sniper_Shot", sniper_shot())
    save(out, "Shotgun_Shot", shotgun_shot())
    save(out, "Carbine_Shot", carbine_shot())
    save(out, "Reload_Shotgun", reload_shotgun())
    save_loop(out, "River_Loop", river_loop())
    save(out, "Radio_Squelch", radio_squelch())
    save(out, "Keypad_Beep", keypad_beep())
    save(out, "Access_Granted", access_granted())
    save(out, "Access_Denied", access_denied())
    save(out, "Gate_Motor", gate_motor())
    save_loop(out, "Data_Chatter", data_chatter(), peak=0.5)
    save(out, "Pistol_Suppressed", suppressed_pistol_v3())
    save(out, "Guard_Shot", guard_shot())
    save(out, "Bullet_Whiz", bullet_whiz())
    save(out, "Impact_Dirt", impact_dirt())
    save(out, "Impact_Metal", impact_metal())
    save(out, "Hit_Flesh", hit_flesh())
    save(out, "Body_Fall", body_fall())
    save(out, "Reload", reload_rifle())
    save(out, "Reload_Pistol", reload_pistol())
    save(out, "Reload_Rifle", reload_rifle())
    save(out, "Reload_SMG", reload_smg())
    save(out, "Reload_Sniper", reload_sniper())
    save(out, "Dry_Fire", dry_fire())
    save(out, "Weapon_Switch", switch_sound())
    for i in range(4):
        save(out, f"Pain_{i + 1}", pain(i), peak=0.85)
        save(out, f"Footstep_{i + 1}", footstep(i), peak=0.9)
    for i in range(2):
        save(out, f"Death_{i + 1}", death(i), peak=0.9)
        save(out, f"Guard_Alert_{i + 1}", guard_shout(i), peak=0.9)
    save(out, "Heartbeat", heartbeat(), peak=0.9)
    save(out, "Breathing_Heavy", heavy_breath(), peak=0.7)
    x = normalize(helicopter_loop(), 0.9)
    data = (np.clip(x, -1, 1) * 32767).astype(np.int16)
    with wave.open(os.path.join(out, "Helicopter_Loop.wav"), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes(data.tobytes())
    print(f"  Helicopter_Loop.wav  {len(x) / SR:.2f}s")


def train_horn(dur=2.6):
    """Two-tone diesel air horn (a minor third), reedy harmonics, a little pitch sag, yard reverb."""
    t = np.arange(n(dur)) / SR
    x = np.zeros_like(t)
    for f0, g in ((311.0, 1.0), (370.0, 0.85), (466.0, 0.4)):
        f = f0 * (1 - 0.012 * np.minimum(1, t / 0.15)) * (1 + 0.002 * np.sin(2 * np.pi * 5.5 * t))
        ph = 2 * np.pi * np.cumsum(f) / SR
        for k in range(1, 8):
            x += g * np.sin(ph * k) / k ** 1.3
    env = np.minimum(1, t / 0.08) * np.minimum(1, (dur - t) / 0.35)
    x = sat(x * env * 0.5, 1.6)
    x = fft_filter(x, lo=180, hi=5000)
    return reverb(x, 2.4, 3000, 0.35)


def siren_loop(seconds=4.0):
    """Base air-raid style siren: a slow rising and falling wail (one cycle per 2 s), loops seamlessly."""
    t = np.arange(n(seconds)) / SR
    f = 620 + 380 * (0.5 - 0.5 * np.cos(2 * np.pi * t / 2.0))
    ph = 2 * np.pi * np.cumsum(f) / SR
    x = sum(np.sin(ph * k) / k ** 1.6 for k in range(1, 6))
    x = sat(x * 0.5, 1.4)
    return fft_filter(x, lo=250, hi=6000)


if __name__ == "__main__":
    if "--only" in sys.argv:
        out = sys.argv[1]
        names = sys.argv[sys.argv.index("--only") + 1:]
        if "Siren_Loop" in names:
            save_loop(out, "Siren_Loop", siren_loop(), peak=0.7)
        if "Train_Horn" in names:
            save(out, "Train_Horn", train_horn(), peak=0.9)
    else:
        main_v3(sys.argv[1] if len(sys.argv) > 1 else "out")
        save(sys.argv[1] if len(sys.argv) > 1 else "out", "Train_Horn", train_horn(), peak=0.9)
        save_loop(sys.argv[1] if len(sys.argv) > 1 else "out", "Siren_Loop", siren_loop(), peak=0.7)
