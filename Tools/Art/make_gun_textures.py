"""
Veilstrike - tileable surface textures for the guns (procedural, original, no downloads).

    python make_gun_textures.py <unity_project_assets_dir>/_Project/Art/Textures/Guns

Writes 512x512 PNGs, all seamless (built from periodic noise):
    GunMetal_Albedo / _Normal / _Mask   machined steel: fine brushing along the barrel, tool marks, worn bright edges
    Polymer_Albedo  / _Normal / _Mask   moulded polymer: fine stipple texture, satin
    Wood_Albedo     / _Normal / _Mask   oiled walnut grain running along the stock
    Rubber_Albedo   / _Normal / _Mask   recoil pad / grips: diamond knurl
Albedo is near-white detail that multiplies the material colour. _Mask is URP Lit's metallic map:
R = metallic, A = smoothness. _Normal is a tangent-space normal map (OpenGL / Y+).
The importer (Editor/GunSkins.cs) puts these on the gun materials by name.
"""
import os
import struct
import sys
import zlib

import numpy as np

N = 512
rng = np.random.default_rng(1414)


def save_png(path, img):
    img = np.clip(img, 0, 1)
    if img.ndim == 2:
        img = np.stack([img] * 3 + [np.ones_like(img)], -1)
    elif img.shape[2] == 3:
        img = np.concatenate([img, np.ones(img.shape[:2] + (1,))], -1)
    h, w, _ = img.shape
    raw = b"".join(b"\x00" + (img[y] * 255 + 0.5).astype(np.uint8).tobytes() for y in range(h))

    def chunk(t, d):
        return struct.pack(">I", len(d)) + t + d + struct.pack(">I", zlib.crc32(t + d) & 0xFFFFFFFF)
    with open(path, "wb") as f:
        f.write(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0))
                + chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b""))
    print("  " + os.path.basename(path))


def noise(beta=1.0, sx=1.0, sy=1.0, lo=0.0):
    """Periodic (seamless) 1/f^beta noise, 0..1. sy > sx gives streaks running along x (u)."""
    fx = np.fft.fftfreq(N)[None, :] * N
    fy = np.fft.fftfreq(N)[:, None] * N
    f = np.sqrt((fx / sx) ** 2 + (fy / sy) ** 2)
    f[0, 0] = 1
    amp = 1.0 / f ** beta
    amp[f < lo] = 0
    amp[0, 0] = 0
    spec = amp * np.exp(2j * np.pi * rng.random((N, N)))
    x = np.real(np.fft.ifft2(spec))
    return (x - x.min()) / (x.max() - x.min())


def normal_from_height(h, strength):
    dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * 0.5 * strength
    dy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * 0.5 * strength
    n = np.stack([-dx, dy, np.ones_like(h)], -1)
    n /= np.linalg.norm(n, axis=-1, keepdims=True)
    return n * 0.5 + 0.5


def mask(metal, smooth):
    return np.stack([metal, np.zeros_like(metal), np.zeros_like(metal), smooth], -1)


def gun_metal(out):
    brush = noise(0.6, sx=1, sy=40)                       # fine streaks along the barrel (u)
    mottle = noise(1.6)                                   # large-scale finish variation
    tool = noise(1.0, sx=1, sy=6, lo=30)                  # milling marks
    wear = noise(1.3)
    wear = np.clip((wear - 0.72) / 0.12, 0, 1) * (noise(0.4) > 0.55)   # bright scuffs where the finish rubbed off
    albedo = 0.86 + 0.06 * (brush - 0.5) + 0.05 * (mottle - 0.5) + 0.03 * (tool - 0.5) + 0.35 * wear
    smooth = 0.5 + 0.12 * (brush - 0.5) + 0.12 * (mottle - 0.5) + 0.25 * wear
    metal = 0.9 + 0.1 * wear
    h = brush * 0.6 + tool * 0.4 - wear * 0.5
    save_png(os.path.join(out, "GunMetal_Albedo.png"), np.stack([albedo] * 3, -1))
    save_png(os.path.join(out, "GunMetal_Normal.png"), normal_from_height(h, 1.6))
    save_png(os.path.join(out, "GunMetal_Mask.png"), mask(metal, smooth))


def polymer(out):
    stipple = noise(0.2, lo=60)                           # fine moulded texture
    mottle = noise(1.8)
    scuff = np.clip((noise(1.2) - 0.75) / 0.1, 0, 1)
    albedo = 0.9 + 0.08 * (stipple - 0.5) + 0.05 * (mottle - 0.5) + 0.12 * scuff
    smooth = 0.32 - 0.12 * (stipple - 0.5) + 0.1 * scuff + 0.05 * (mottle - 0.5)
    save_png(os.path.join(out, "Polymer_Albedo.png"), np.stack([albedo] * 3, -1))
    save_png(os.path.join(out, "Polymer_Normal.png"), normal_from_height(stipple, 3.0))
    save_png(os.path.join(out, "Polymer_Mask.png"), mask(np.zeros_like(albedo), smooth))


def wood(out):
    y = np.arange(N)[:, None] / N
    warp = noise(2.2) * 0.08 + noise(1.6) * 0.015
    rings = np.sin((y + warp) * 2 * np.pi * 22) * 0.5 + 0.5          # grain lines along u (the stock's length)
    rings = rings ** 3
    pores = noise(0.5, sx=1, sy=30, lo=40)
    fig = noise(1.5)
    tone = 1.0 - 0.28 * rings - 0.08 * (pores - 0.5) - 0.1 * (fig - 0.5)
    albedo = np.stack([tone * 1.0, tone * 0.93, tone * 0.85], -1)    # warm streaks
    smooth = 0.42 + 0.1 * (fig - 0.5) - 0.12 * rings
    h = rings * 0.4 + pores * 0.6
    save_png(os.path.join(out, "Wood_Albedo.png"), np.clip(albedo, 0, 1))
    save_png(os.path.join(out, "Wood_Normal.png"), normal_from_height(h, 1.2))
    save_png(os.path.join(out, "Wood_Mask.png"), mask(np.zeros_like(tone), smooth))


def rubber(out):
    u = np.arange(N)[None, :] / N
    v = np.arange(N)[:, None] / N
    k = 24
    knurl = np.minimum(np.abs(((u + v) * k) % 1 - 0.5), np.abs(((u - v) * k) % 1 - 0.5)) * 2   # diamond pattern
    grit = noise(0.2, lo=80)
    albedo = 0.92 + 0.06 * (grit - 0.5) + 0.04 * knurl
    smooth = 0.12 + 0.05 * (grit - 0.5)
    save_png(os.path.join(out, "Rubber_Albedo.png"), np.stack([albedo] * 3, -1))
    save_png(os.path.join(out, "Rubber_Normal.png"), normal_from_height(knurl * 0.8 + grit * 0.2, 4.0))
    save_png(os.path.join(out, "Rubber_Mask.png"), mask(np.zeros_like(albedo), smooth))


if __name__ == "__main__":
    out = sys.argv[1] if len(sys.argv) > 1 else "out"
    os.makedirs(out, exist_ok=True)
    gun_metal(out)
    polymer(out)
    wood(out)
    rubber(out)
