"""
Veilstrike - original background music, composed in code (numpy only, no samples, no downloads).

    python make_music.py <Resources/Music dir>

Writes three seamless stereo loops, 16-bit 44.1 kHz:
  Music_Menu     - main menu / headquarters. Slow, dark, cinematic: D minor strings, piano-like arpeggio, low hits.
  Music_Stealth  - during a mission while you're unseen. Tense: low drone, ticking pulse, heartbeat sub, rising
                   dissonant swells. Quiet enough to hear footsteps under it.
  Music_Combat   - fades in over the stealth layer when guards are fighting you or the alarm is up. Driving
                   16th-note bass ostinato, war drums, string stabs. Same key and tempo family as Stealth so the
                   crossfade is smooth.
  Music_OpsDay   - daytime infiltration missions (M1, M2, M4): steady cello ostinato, muted war drum, brass swells.
  Music_OpsNight - night missions (M3, M5, M6, M7): near-silent drone, sonar pings, heartbeat, low piano menace.
  Music_Extract  - the last objective (extraction / escape): urgent 8th pulse, climbing strings, big drums.
  Music_Victory, Music_Failure - short stings when a mission ends (not looped).
  (Music_Stealth stays as the fallback mission layer.)
Loops wrap their reverb tail back onto the start, so they repeat without a seam.
"""
import os
import sys
import wave

import numpy as np

SR = 44100
rng = np.random.default_rng(7)


# ------------------------------------------------------------------ building blocks
def hz(midi):
    return 440.0 * 2 ** ((midi - 69) / 12)


def t_of(sec):
    return np.arange(int(sec * SR)) / SR


def env_adsr(n, a, d, s, r, sustain_sec=None):
    """Attack / decay / sustain level / release, all seconds except s (0-1)."""
    total = n / SR
    hold = max(0.0, total - a - d - r) if sustain_sec is None else sustain_sec
    pts_t = [0, a, a + d, a + d + hold, a + d + hold + r]
    pts_v = [0, 1, s, s, 0]
    return np.interp(np.arange(n) / SR, pts_t, pts_v)


def saw(f, sec, detune=0.0, phase=0.0):
    t = t_of(sec)
    ph = (t * f * (1 + detune) + phase) % 1.0
    return 2 * ph - 1


def lowpass(x, hz_cut, slope=4):
    X = np.fft.rfft(x, axis=0)
    f = np.fft.rfftfreq(x.shape[0], 1 / SR)
    g = 1 / (1 + (f / hz_cut) ** slope)
    return np.fft.irfft(X * (g[:, None] if x.ndim == 2 else g), x.shape[0], axis=0)


def highpass(x, hz_cut, slope=4):
    return x - lowpass(x, hz_cut, slope)


def add(buf, x, at):
    """Mix mono or stereo x into stereo buf at time `at` (seconds); wraps past the end (loops)."""
    i = int(at * SR) % buf.shape[0]
    x = x.copy()
    f = min(int(0.003 * SR), x.shape[0] // 4)   # 3 ms fades on every note: no clicks
    if f > 1:
        ramp = np.linspace(0, 1, f)
        if x.ndim == 2:
            ramp = ramp[:, None]
        x[:f] *= ramp
        x[-f:] *= ramp[::-1]
    if x.ndim == 1:
        x = np.stack([x, x], axis=1)
    n = x.shape[0]
    end = i + n
    if end <= buf.shape[0]:
        buf[i:end] += x
    else:
        k = buf.shape[0] - i
        buf[i:] += x[:k]
        rest = x[k:]
        while len(rest):
            m = min(len(rest), buf.shape[0])
            buf[:m] += rest[:m]
            rest = rest[m:]


def pan(x, p):
    """p -1 (left) .. 1 (right), equal power."""
    a = (p + 1) * np.pi / 4
    return np.stack([x * np.cos(a), x * np.sin(a)], axis=1)


def reverb(buf, seconds=3.0, wet=0.3, damp=3500, predelay=0.02):
    """Convolution with decaying, decorrelated stereo noise; circular, so the tail wraps around the loop."""
    n = int(seconds * SR)
    t = np.arange(n) / SR
    out = buf * (1 - wet * 0.5)
    for ch in range(2):
        ir = rng.standard_normal(n) * np.exp(-t * 6.9 / seconds)
        ir = lowpass(ir, damp)
        ir[: int(predelay * SR)] = 0
        ir /= np.sqrt(np.sum(ir ** 2)) + 1e-9
        L = buf.shape[0]
        Y = np.fft.irfft(np.fft.rfft(buf[:, ch], L) * np.fft.rfft(ir, L), L)   # circular = seamless loop
        out[:, ch] += Y * wet
    return out


def delay(buf, sec, fb=0.35, wet=0.3):
    out = buf.copy()
    d = int(sec * SR)
    echo = buf.copy()
    for _ in range(6):
        echo = np.roll(echo, d, axis=0) * fb
        out += echo * wet / fb
        # ping-pong
        echo = echo[:, ::-1]
    return out


# ------------------------------------------------------------------ instruments
def strings(midi, sec, gain=0.15, bright=1400, attack=1.2, release=1.5):
    """Ensemble pad: 5 detuned saws, slow attack, low-passed, light vibrato."""
    t = t_of(sec + release)
    x = np.zeros(len(t))
    for k, dt in enumerate((-0.006, -0.0025, 0, 0.003, 0.0065)):
        vib = 1 + 0.0025 * np.sin(2 * np.pi * (5.2 + k * 0.3) * t + k)
        ph = np.cumsum(hz(midi) * (1 + dt) * vib) / SR
        x += 2 * (ph % 1) - 1
    x = lowpass(x / 5, bright, 2)
    return x * env_adsr(len(x), attack, 0.4, 0.85, release) * gain


def pluck(midi, sec=1.4, gain=0.2, bright=3000):
    """Piano / harp-like: sum of decaying harmonics with a soft hammer noise."""
    t = t_of(sec)
    f = hz(midi)
    x = np.zeros(len(t))
    for h, a in ((1, 1.0), (2, 0.45), (3, 0.22), (4, 0.12), (5, 0.06), (6, 0.04)):
        if f * h > bright * 2:
            break
        x += a * np.sin(2 * np.pi * f * h * t * (1 + 0.0004 * h * h)) * np.exp(-t * (2.2 + h * 1.1))
    x[: int(0.004 * SR)] *= np.linspace(0, 1, int(0.004 * SR))
    return x * gain


def sub(midi, sec, gain=0.35):
    gain *= 0.5
    t = t_of(sec)
    x = np.sin(2 * np.pi * hz(midi) * t) + 0.25 * np.sin(4 * np.pi * hz(midi) * t)
    return x * env_adsr(len(x), 0.01, 0.15, 0.6, 0.12) * gain


def bass_pluck(midi, sec=0.22, gain=0.35, cut=900):
    t = t_of(sec)
    x = saw(hz(midi), sec) * 0.6 + np.sin(2 * np.pi * hz(midi) * t)
    x = lowpass(x, cut, 2)
    return x * np.exp(-t * 9) * gain


def boom(gain=0.8, f0=70, f1=34, decay=0.9):
    gain *= 0.55
    """Cinematic low hit: falling sine + a short noise thump."""
    t = t_of(decay * 2.5)
    f = f1 + (f0 - f1) * np.exp(-t * 7)
    x = np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-t / decay)
    nz = lowpass(rng.standard_normal(len(t)), 600) * np.exp(-t * 30) * 0.5
    return (x + nz) * gain


def taiko(gain=0.6, f0=120, decay=0.35):
    gain *= 0.6
    t = t_of(decay * 3)
    f = 60 + (f0 - 60) * np.exp(-t * 18)
    x = np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-t / decay)
    skin = lowpass(highpass(rng.standard_normal(len(t)), 200), 2500) * np.exp(-t * 40) * 0.6
    return (x + skin) * gain


def snare(gain=0.35):
    t = t_of(0.35)
    nz = lowpass(highpass(rng.standard_normal(len(t)), 900), 7000) * np.exp(-t * 14)
    tone = np.sin(2 * np.pi * 185 * t) * np.exp(-t * 30)
    return (nz * 0.8 + tone * 0.5) * gain


def tick(gain=0.12, bright=7000):
    gain *= 0.35          # the tilt EQ in finish() lifts these a lot
    t = t_of(0.05)
    return highpass(rng.standard_normal(len(t)), bright) * np.exp(-t * 120) * gain


def heartbeat(gain=0.5):
    gain *= 0.6
    t = t_of(0.5)
    def thump(f):
        return np.sin(2 * np.pi * f * t) * np.exp(-t * 16)
    x = thump(55)
    x2 = np.zeros_like(x)
    k = int(0.18 * SR)
    x2[k:] = thump(50)[: len(x) - k] * 0.7
    return (x + x2) * gain


def swell(midis, sec, gain=0.12, bright=2200):
    """Rising string cluster: fades in over `sec`, cut off at the top."""
    x = sum(strings(m, sec, 1.0, bright, attack=sec * 0.9, release=0.25) for m in midis) / len(midis)
    return x * gain


def riser(sec, gain=0.15):
    t = t_of(sec)
    nz = rng.standard_normal(len(t))
    out = np.zeros(len(t))
    # sweep the band upwards in chunks
    chunks = 16
    for c in range(chunks):
        a, b = c * len(t) // chunks, (c + 1) * len(t) // chunks
        out[a:b] = lowpass(nz[a:b], 400 + 6000 * (c / chunks) ** 2)
    return out * (t / sec) ** 2 * gain


# ------------------------------------------------------------------ tracks
def finish(buf, peak=0.8):
    buf = buf - buf.mean(axis=0)
    # tilt EQ for phone speakers: cut the deep sub, lift mids and presence
    buf = highpass(buf, 45, 4)
    buf = buf + 1.2 * highpass(buf, 250, 2) + 0.8 * highpass(buf, 1800, 2)
    buf = np.tanh(buf / (np.abs(buf).max() + 1e-9) * 1.4) / np.tanh(1.4)
    return buf * peak


def menu_theme():
    bpm = 76
    beat = 60 / bpm
    bars = 16                                 # 4/4
    L = int(bars * 4 * beat * SR)
    buf = np.zeros((L, 2))
    # D minor: Dm - Bb - Gm - A (x2), then Dm - F - C - A
    prog = [(50, [62, 65, 69]), (46, [62, 65, 70]), (43, [62, 67, 70]), (45, [61, 64, 69])] * 2 + \
           [(50, [62, 65, 69]), (41, [60, 65, 69]), (48, [60, 64, 67]), (45, [61, 64, 69])] * 2
    bar = 4 * beat
    for i, (root, chord) in enumerate(prog[:bars]):
        at = i * bar
        for k, m in enumerate(chord):
            add(buf, pan(strings(m - 12, bar, 0.09, 1300), (k - 1) * 0.5), at)
        add(buf, strings(root - 12, bar, 0.08, 500), at)
        add(buf, sub(root - 12, bar * 0.95, 0.18), at)
        if i % 2 == 0:
            add(buf, boom(0.55), at)
        add(buf, boom(0.25, 60, 38, 0.6), at + 2.5 * beat)
        if i >= 4:   # arpeggio enters on the second pass
            pattern = [chord[0], chord[1], chord[2], chord[1] + 12, chord[2], chord[1]]
            for s in range(8):
                m = pattern[s % len(pattern)]
                add(buf, pan(pluck(m, 1.6, 0.11), 0.35 * np.sin(s)), at + s * beat / 2)
        if i >= 8 and i % 4 == 3:
            add(buf, riser(bar, 0.06), at)
    # high lonely melody on the last 8 bars
    mel = [(74, 2), (72, 1), (69, 1), (70, 3), (69, 1), (67, 2), (65, 2), (64, 4),
           (74, 2), (76, 1), (77, 1), (76, 3), (72, 1), (73, 4), (None, 4)]
    at = 8 * bar
    for m, beats in mel:
        if m:
            add(buf, pan(strings(m, beats * beat, 0.07, 2600, 0.25, 0.8), -0.2), at)
        at += beats * beat
    buf = delay(buf, beat * 0.75, 0.3, 0.18)
    buf = reverb(buf, 3.6, 0.42, 3200)
    return finish(buf, 0.75)


def stealth_theme():
    bpm = 96
    beat = 60 / bpm
    bars = 16
    L = int(bars * 4 * beat * SR)
    buf = np.zeros((L, 2))
    bar = 4 * beat
    # drone: D + A, slowly breathing, with a low-passed rumble
    for i in range(0, bars, 4):
        add(buf, strings(38, 4 * bar, 0.07, 380, 2.5, 2.5), i * bar)
        add(buf, strings(45, 4 * bar, 0.04, 450, 3.0, 2.5), i * bar)
    rumble = lowpass(rng.standard_normal(L), 90)
    rumble = rumble / np.abs(rumble).max() * 0.015
    buf += np.stack([rumble, np.roll(rumble, 3000)], axis=1)
    for i in range(bars):
        at = i * bar
        # ticking clock: 8ths, accent on beats, pans slightly
        for s in range(8):
            add(buf, pan(tick(0.07 if s % 2 else 0.11), 0.3 if s % 2 else -0.3), at + s * beat / 2)
        # heartbeat-like sub on 1 (and 3 in the second half)
        add(buf, heartbeat(0.45), at)
        if i >= 8:
            add(buf, heartbeat(0.3), at + 2 * beat)
        # muted bass pulse on D, moving to Eb (dark half-step) every 4th bar
        root = 39 if i % 4 == 3 else 38
        for s in (0, 3, 6):
            add(buf, bass_pluck(root, 0.25, 0.18, 500), at + s * beat / 2)
    # dissonant swells: D/Eb cluster, then A/Bb
    for i, cl in ((2, [62, 63]), (6, [69, 70]), (10, [62, 63, 69]), (14, [57, 58, 65])):
        add(buf, pan(swell(cl, 2 * bar, 0.16, 2000), 0.25 if i % 4 == 2 else -0.25), i * bar)
    # sparse, high "glass" notes
    for i, m in ((1, 86), (5, 87), (9, 81), (13, 82)):
        add(buf, pan(pluck(m, 2.5, 0.05, 6000), 0.6 if i % 8 == 1 else -0.6), i * bar + beat)
    buf = delay(buf, beat * 0.75, 0.4, 0.22)
    buf = reverb(buf, 4.0, 0.45, 2600)
    return finish(buf, 0.6)


def combat_theme():
    bpm = 128
    beat = 60 / bpm
    bars = 16
    L = int(bars * 4 * beat * SR)
    buf = np.zeros((L, 2))
    bar = 4 * beat
    s16 = beat / 4
    # bass ostinato in D minor, 16ths
    riffs = {
        38: [38, 38, 50, 38, 38, 48, 38, 46, 38, 38, 50, 38, 45, 38, 46, 48],
        34: [34, 34, 46, 34, 34, 45, 34, 43, 34, 34, 46, 34, 41, 34, 43, 45],
        36: [36, 36, 48, 36, 36, 46, 36, 45, 36, 36, 48, 36, 43, 36, 45, 46],
        33: [33, 33, 45, 33, 33, 44, 33, 45, 33, 45, 33, 45, 40, 44, 45, 49],
    }
    order = [38, 38, 34, 33, 38, 38, 36, 33] * 2
    chords = {38: [62, 65, 69], 34: [62, 65, 70], 36: [60, 64, 67], 33: [61, 64, 69]}
    for i, root in enumerate(order[:bars]):
        at = i * bar
        for k, m in enumerate(riffs[root]):
            add(buf, pan(bass_pluck(m, 0.16, 0.15 if k % 4 == 0 else 0.11, 1600), 0.0), at + k * s16)
        add(buf, sub(root - 12 if root > 35 else root, bar * 0.98, 0.16), at)
        # drums: taiko on 1 and the "and" of 2, big boom every 2 bars, snare on 2 and 4
        add(buf, taiko(0.55), at)
        add(buf, taiko(0.4, 105), at + 1.5 * beat)
        add(buf, taiko(0.45), at + 2 * beat)
        add(buf, taiko(0.35, 140), at + 3.5 * beat)
        add(buf, pan(snare(0.3), 0.1), at + beat)
        add(buf, pan(snare(0.3), 0.1), at + 3 * beat)
        if i % 2 == 0:
            add(buf, boom(0.5, 75, 36, 0.7), at)
        for s in range(16):
            add(buf, pan(tick(0.05 if s % 2 else 0.08, 8000), 0.4), at + s * s16)
        if i % 4 == 3:   # fill
            for s in range(4):
                add(buf, taiko(0.3 + s * 0.08, 150 - s * 10), at + 3 * beat + s * s16)
        # string stabs on the off-beats, from bar 4
        if i >= 4:
            for st in (0.5, 2.5):
                for k, m in enumerate(chords[root]):
                    stab = strings(m, beat * 0.35, 0.09, 3500, 0.01, 0.15)
                    add(buf, pan(stab, (k - 1) * 0.6), at + st * beat)
        # high tension line from bar 8
        if i >= 8:
            add(buf, pan(strings(chords[root][2] + 12, bar, 0.05, 3200, 0.3, 0.4), -0.3), at)
        if i in (7, 15):
            add(buf, riser(bar, 0.1), at)
    buf = reverb(buf, 2.2, 0.28, 4500)
    return finish(buf, 0.82)


def ops_day_theme():
    """Daytime infiltration (M1, M2, M4): C minor, 84 BPM. Low cello ostinato, a muted war drum every bar,
    slow brass-like swells and a lonely high motif. Serious and steady - you are working, not panicking."""
    bpm = 84
    beat = 60 / bpm
    bars = 16
    L = int(bars * 4 * beat * SR)
    buf = np.zeros((L, 2))
    bar = 4 * beat
    roots = [36, 36, 32, 34, 36, 36, 31, 34] * 2          # C  C  Ab Bb  C  C  G  Bb
    chords = {36: [60, 63, 67], 32: [60, 63, 68], 34: [62, 65, 70], 31: [62, 67, 71]}
    for i, r in enumerate(roots):
        at = i * bar
        # cello ostinato: root-root-fifth-root in 8ths, short and dry
        for k, m in enumerate([r, r, r + 7, r, r + 12, r, r + 7, r + 3]):
            add(buf, pan(strings(m + 12, beat * 0.42, 0.07 if k % 2 else 0.1, 900, 0.02, 0.12), -0.15), at + k * beat / 2)
        add(buf, sub(r, bar * 0.98, 0.12), at)
        # muted war drum: 1 and the "and" of 3
        add(buf, taiko(0.32, 95, 0.5), at)
        add(buf, taiko(0.2, 110, 0.4), at + 2.5 * beat)
        if i % 4 == 0:
            add(buf, boom(0.4, 60, 32, 1.2), at)
        # brass-like swell on the chord, every 2 bars from bar 2
        if i >= 2 and i % 2 == 0:
            add(buf, pan(swell(chords[r], 2 * bar, 0.1, 1500), 0.2), at)
        # clock ticks, quiet
        for s8 in range(8):
            add(buf, pan(tick(0.04 if s8 % 2 else 0.06, 6500), 0.35), at + s8 * beat / 2)
    # lonely motif: G - Ab - G - Eb (high, sparse)
    for i, m in ((4, 79), (5, 80), (8, 79), (9, 75), (12, 79), (13, 80), (14, 84), (15, 79)):
        add(buf, pan(strings(m, bar * 0.9, 0.035, 3000, 0.6, 1.2), -0.35), i * bar)
    buf = delay(buf, beat * 0.75, 0.3, 0.15)
    buf = reverb(buf, 3.5, 0.38, 3000)
    return finish(buf, 0.62)


def ops_night_theme():
    """Night operations (M3, M5, M6, M7): Bb minor, 70 BPM, very sparse. Deep drone, distant sonar-like pings,
    a slow heartbeat, a low piano figure and dissonant clusters that never resolve. Cold and dangerous."""
    bpm = 70
    beat = 60 / bpm
    bars = 12
    L = int(bars * 4 * beat * SR)
    buf = np.zeros((L, 2))
    bar = 4 * beat
    for i in range(0, bars, 4):
        add(buf, strings(34, 4 * bar, 0.08, 300, 3.0, 3.0), i * bar)      # Bb drone
        add(buf, strings(41, 4 * bar, 0.035, 380, 3.5, 3.0), i * bar)     # F
    rumble = lowpass(rng.standard_normal(L), 70)
    rumble = rumble / np.abs(rumble).max() * 0.02
    buf += np.stack([rumble, np.roll(rumble, 5000)], axis=1)
    for i in range(bars):
        at = i * bar
        add(buf, heartbeat(0.38), at)
        add(buf, heartbeat(0.22), at + 2 * beat)
        # low piano figure: Bb - Db - C - Gb (half-step menace)
        for k, m in enumerate([46, 49, 48, 42] if i % 2 == 0 else [46, 49, 51, 45]):
            add(buf, pan(pluck(m, 2.2, 0.09, 1500), -0.2), at + k * beat)
    # sonar pings far away
    for i, m in ((1, 94), (3, 93), (6, 94), (9, 89), (11, 94)):
        ping = pluck(m, 3.0, 0.035, 9000)
        add(buf, pan(ping, 0.7 if i % 2 else -0.7), i * bar + 1.5 * beat)
    for i, cl in ((2, [58, 59]), (5, [65, 66]), (8, [58, 59, 64]), (10, [53, 54, 61])):
        add(buf, pan(swell(cl, 2 * bar, 0.12, 1600), 0.3 if i % 2 else -0.3), i * bar)
    buf = delay(buf, beat * 1.5, 0.45, 0.25)
    buf = reverb(buf, 5.0, 0.55, 2200)
    return finish(buf, 0.58)


def extract_theme():
    """Extraction / escape - the last objective: F minor, 112 BPM. Driving 8th pulse, rising string line,
    big drums every bar, a riser every 4 bars. Urgent but not full combat."""
    bpm = 112
    beat = 60 / bpm
    bars = 16
    L = int(bars * 4 * beat * SR)
    buf = np.zeros((L, 2))
    bar = 4 * beat
    roots = [41, 41, 37, 39, 41, 41, 36, 39] * 2            # F F Db Eb F F C Eb
    chords = {41: [65, 68, 72], 37: [65, 68, 73], 39: [63, 67, 70], 36: [64, 67, 72]}
    for i, r in enumerate(roots):
        at = i * bar
        for k in range(8):
            add(buf, bass_pluck(r + (12 if k % 4 == 2 else 0), 0.2, 0.15 if k % 2 == 0 else 0.1, 1100), at + k * beat / 2)
        add(buf, sub(r - 12 if r > 37 else r, bar * 0.98, 0.13), at)
        add(buf, taiko(0.5, 115), at)
        add(buf, taiko(0.32, 130), at + 1.5 * beat)
        add(buf, taiko(0.42, 115), at + 2 * beat)
        add(buf, pan(snare(0.22), 0.1), at + 3 * beat)
        for s16 in range(16):
            add(buf, pan(tick(0.04 if s16 % 2 else 0.06, 7500), -0.3), at + s16 * beat / 4)
        # rising sustained strings: the top note climbs every 4 bars
        lift = (i // 4) * 2
        add(buf, pan(strings(chords[r][1] + lift, bar, 0.06, 2600, 0.4, 0.5), 0.3), at)
        add(buf, pan(strings(chords[r][0], bar, 0.05, 1800, 0.4, 0.5), -0.3), at)
        if i % 4 == 3:
            add(buf, riser(bar, 0.09), at)
    buf = reverb(buf, 2.6, 0.3, 4000)
    return finish(buf, 0.78)


def victory_sting():
    """Mission complete: 7 s, Ab major lift out of the minor world - low boom, warm chord, a rising fifth."""
    L = int(7.5 * SR)
    buf = np.zeros((L, 2))
    add(buf, boom(0.6, 70, 34, 1.6), 0)
    for k, m in enumerate([56, 63, 68, 72, 75]):
        add(buf, pan(strings(m, 5.5, 0.09, 2600, 0.25 + k * 0.05, 2.0), (k - 2) * 0.3), 0.05 * k)
    add(buf, pan(strings(80, 4.0, 0.06, 3500, 0.5, 2.0), 0.0), 1.4)
    add(buf, pan(strings(87, 3.0, 0.04, 4000, 0.6, 2.0), 0.0), 2.4)
    buf = reverb(buf, 3.5, 0.4, 3500)
    return finish(buf, 0.75)


def failure_sting():
    """Mission failed: 6 s, falling low cluster with a dull hit."""
    L = int(6.5 * SR)
    buf = np.zeros((L, 2))
    add(buf, boom(0.7, 55, 28, 2.0), 0)
    for k, m in enumerate([38, 44, 45, 51]):
        add(buf, pan(strings(m, 4.5, 0.09, 700, 0.05, 2.5), (k - 1.5) * 0.3), 0)
    add(buf, pan(swell([62, 63], 3.0, 0.08, 1200), 0.2), 1.0)
    buf = reverb(buf, 4.0, 0.45, 2000)
    return finish(buf, 0.7)


def save(out, name, buf):
    data = (np.clip(buf, -1, 1) * 32767).astype(np.int16)
    with wave.open(os.path.join(out, name + ".wav"), "wb") as w:
        w.setnchannels(2)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(data.tobytes())
    print(f"  {name}.wav  {buf.shape[0] / SR:.1f}s")


if __name__ == "__main__":
    if len(sys.argv) < 2:
        print(__doc__)
        sys.exit(1)
    out = sys.argv[1]
    os.makedirs(out, exist_ok=True)
    save(out, "Music_Menu", menu_theme())
    save(out, "Music_Stealth", stealth_theme())
    save(out, "Music_Combat", combat_theme())
    save(out, "Music_OpsDay", ops_day_theme())
    save(out, "Music_OpsNight", ops_night_theme())
    save(out, "Music_Extract", extract_theme())
    save(out, "Music_Victory", victory_sting())
    save(out, "Music_Failure", failure_sting())
