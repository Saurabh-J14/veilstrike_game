"""
Veilstrike - logo, app icon, button icons and UI shapes, drawn in code (signed-distance shapes).

    python make_ui_art.py <unity_assets_project_dir>      e.g. D:/VeilStrike/Game/Assets/_Project

Writes:
  Art/Branding/AppIcon.png              1024  full icon (Play Store / legacy launcher)
  Art/Branding/AppIcon_Foreground.png   432   adaptive icon foreground (emblem, transparent)
  Art/Branding/AppIcon_Background.png   432   adaptive icon background
  Resources/UI/Logo_Emblem.png          1024  emblem, transparent (splash, menu)
  Resources/UI/Logo_Studio.png          1024  Novaroot Games mark, transparent
  Resources/UI/Icon_*.png               256   white glyphs for buttons
  Resources/UI/Circle.png, Ring.png, Panel.png, Gradient.png, Vignette.png
All original artwork.
"""
import math
import os
import struct
import sys
import zlib

import numpy as np

GOLD = np.array([0.91, 0.64, 0.24])
GOLD_LIGHT = np.array([1.0, 0.82, 0.45])
DARK = np.array([0.055, 0.075, 0.095])
DARK2 = np.array([0.11, 0.15, 0.18])
WHITE = np.array([1.0, 1.0, 1.0])


# ---------------------------------------------------------------- PNG
def save_png(path, rgba):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    h, w, _ = rgba.shape
    data = (np.clip(rgba, 0, 1) * 255 + 0.5).astype(np.uint8)
    raw = b"".join(b"\x00" + data[y].tobytes() for y in range(h))
    def chunk(t, d):
        return struct.pack(">I", len(d)) + t + d + struct.pack(">I", zlib.crc32(t + d) & 0xFFFFFFFF)
    png = b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0)) \
        + chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b"")
    with open(path, "wb") as f:
        f.write(png)
    print("  ", os.path.relpath(path))


# ---------------------------------------------------------------- SDF shapes (coords in -1..1, y up)
def grid(n):
    c = (np.arange(n) + 0.5) / n * 2 - 1
    x, y = np.meshgrid(c, -c)
    return x, y


def circle(x, y, cx, cy, r):
    return np.hypot(x - cx, y - cy) - r


def ring(x, y, cx, cy, r, t):
    return np.abs(np.hypot(x - cx, y - cy) - r) - t / 2


def box(x, y, cx, cy, hw, hh, r=0.0):
    qx, qy = np.abs(x - cx) - hw + r, np.abs(y - cy) - hh + r
    return np.hypot(np.maximum(qx, 0), np.maximum(qy, 0)) + np.minimum(np.maximum(qx, qy), 0) - r


def segment(x, y, ax, ay, bx, by, t):
    px, py, dx, dy = x - ax, y - ay, bx - ax, by - ay
    h = np.clip((px * dx + py * dy) / (dx * dx + dy * dy), 0, 1)
    return np.hypot(px - dx * h, py - dy * h) - t / 2


def polygon(x, y, pts):
    """Signed distance to a closed polygon (negative inside)."""
    d = np.full(x.shape, 1e9)
    inside = np.zeros(x.shape, bool)
    n = len(pts)
    for i in range(n):
        (ax, ay), (bx, by) = pts[i], pts[(i + 1) % n]
        d = np.minimum(d, segment(x, y, ax, ay, bx, by, 0))
        cond = ((ay > y) != (by > y)) & (x < (bx - ax) * (y - ay) / (by - ay + 1e-12) + ax)
        inside ^= cond
    return np.where(inside, -d, d)


def arc(x, y, cx, cy, r, t, a0, a1):
    """Ring segment from angle a0 to a1 (degrees, counter-clockwise), round caps."""
    ang = np.degrees(np.arctan2(y - cy, x - cx)) % 360
    a0, a1 = a0 % 360, a1 % 360
    on = (ang >= a0) & (ang <= a1) if a0 <= a1 else (ang >= a0) | (ang <= a1)
    d_ring = np.abs(np.hypot(x - cx, y - cy) - r) - t / 2
    caps = np.minimum(circle(x, y, cx + r * math.cos(math.radians(a0)), cy + r * math.sin(math.radians(a0)), t / 2),
                      circle(x, y, cx + r * math.cos(math.radians(a1)), cy + r * math.sin(math.radians(a1)), t / 2))
    return np.where(on, d_ring, caps)


def union(*ds):
    return np.minimum.reduce(ds)


def subtract(a, b):
    return np.maximum(a, -b)


def alpha(d, n, soft=1.0):
    aa = soft * 2.0 / n
    return np.clip(0.5 - d / aa, 0, 1)


def layer(rgb, a):
    out = np.zeros(a.shape + (4,))
    out[..., :3] = rgb
    out[..., 3] = a
    return out


def over(dst, src):
    a = src[..., 3:4]
    out = dst.copy()
    out[..., :3] = src[..., :3] * a + dst[..., :3] * dst[..., 3:4] * (1 - a)
    out[..., 3:4] = a + dst[..., 3:4] * (1 - a)
    nz = out[..., 3:4] > 1e-6
    out[..., :3] = np.where(nz, out[..., :3] / np.maximum(out[..., 3:4], 1e-6), 0)
    return out


# ---------------------------------------------------------------- emblem
def emblem_layers(n, scale=1.0):
    x, y = grid(n)
    x, y = x / scale, y / scale
    # outer shield: elongated hexagon, pointed bottom
    shield = [(0, 0.95), (0.72, 0.62), (0.72, -0.18), (0, -0.95), (-0.72, -0.18), (-0.72, 0.62)]
    d_shield = polygon(x, y, shield)
    shield_outline = np.abs(d_shield + 0.045) - 0.04
    shield_fill = d_shield + 0.10
    # V of two blades
    left_blade = [(-0.50, 0.50), (-0.30, 0.50), (0.0, -0.42), (-0.06, -0.60)]
    right_blade = [(0.50, 0.50), (0.30, 0.50), (0.0, -0.42), (0.06, -0.60)]
    d_v = union(polygon(x, y, left_blade), polygon(x, y, right_blade))
    # veil slash: a thin diagonal band cutting through the V
    slash = polygon(x, y, [(-0.62, 0.14), (0.62, 0.30), (0.62, 0.24), (-0.62, 0.08)])
    d_v_cut = subtract(d_v, polygon(x, y, [(-0.62, 0.19), (0.62, 0.35), (0.62, 0.21), (-0.62, 0.05)]))
    # crosshair ticks around the shield
    ticks = union(segment(x, y, 0, 0.99, 0, 1.12, 0.05), segment(x, y, 0, -0.99, 0, -1.12, 0.05),
                  segment(x, y, 0.78, 0.22, 0.93, 0.22, 0.05), segment(x, y, -0.78, 0.22, -0.93, 0.22, 0.05))
    return x, y, dict(fill=shield_fill, outline=shield_outline, v=d_v_cut, slash=slash, ticks=ticks)


def draw_emblem(n, scale=1.0, with_fill=True):
    x, y, L = emblem_layers(n, scale)
    img = np.zeros((n, n, 4))
    if with_fill:
        # dark plate inside the shield with a soft top highlight
        shade = DARK2 * (0.75 + 0.35 * np.clip((y + 1) / 2, 0, 1))[..., None]
        img = over(img, layer(shade, alpha(L["fill"], n)))
    gold_grad = GOLD[None, None] * (0.85 + 0.25 * np.clip((y[..., None] + 1) / 2, 0, 1))
    img = over(img, layer(gold_grad, alpha(L["outline"], n)))
    img = over(img, layer(gold_grad, alpha(L["ticks"], n)))
    img = over(img, layer(WHITE * 0.96, alpha(L["v"], n)))
    img = over(img, layer(GOLD_LIGHT, alpha(L["slash"], n)))
    return img


def leaf(x, y, cx, cy, length, width, angle_deg):
    """Vesica leaf: intersection of two circles, rotated."""
    a = math.radians(angle_deg)
    lx = (x - cx) * math.cos(a) + (y - cy) * math.sin(a)
    ly = -(x - cx) * math.sin(a) + (y - cy) * math.cos(a)
    half = length / 2
    r = (half * half + width * width) / (2 * width)
    return np.maximum(circle(lx, ly, half, -(r - width), r), circle(lx, ly, half, r - width, r))


def draw_studio(n):
    """Novaroot Games: teal disc, white sprout with two leaves above a ground line and three roots."""
    x, y = grid(n)
    teal = np.array([0.20, 0.62, 0.55])
    disc = circle(x, y, 0, 0, 0.92)
    stem = segment(x, y, 0, -0.10, 0, 0.30, 0.08)
    leaves = union(leaf(x, y, 0, 0.26, 0.62, 0.17, 35), leaf(x, y, 0, 0.16, 0.50, 0.14, 150))
    ground = segment(x, y, -0.48, -0.12, 0.48, -0.12, 0.07)
    roots = union(segment(x, y, 0, -0.12, -0.28, -0.55, 0.06), segment(x, y, 0, -0.12, 0, -0.66, 0.06),
                  segment(x, y, 0, -0.12, 0.28, -0.55, 0.06))
    img = layer(teal * (0.8 + 0.3 * np.clip((y[..., None] + 1) / 2, 0, 1)), alpha(disc, n))
    img = over(img, layer(WHITE, alpha(union(stem, leaves, ground, roots), n)))
    return img


# ---------------------------------------------------------------- icons (white glyphs)
def icon(n, name):
    x, y = grid(n)
    t = 0.12
    if name == "Fire":        # bullet
        d = union(box(x, y, 0, -0.22, 0.22, 0.42, 0.04),
                  polygon(x, y, [(-0.22, 0.2), (0.22, 0.2), (0.12, 0.55), (0, 0.72), (-0.12, 0.55)]))
        d = subtract(d, box(x, y, 0, -0.42, 0.3, 0.025))
    elif name == "Aim":       # crosshair
        d = union(ring(x, y, 0, 0, 0.5, t), circle(x, y, 0, 0, 0.08),
                  segment(x, y, 0, 0.62, 0, 0.88, t), segment(x, y, 0, -0.62, 0, -0.88, t),
                  segment(x, y, 0.62, 0, 0.88, 0, t), segment(x, y, -0.62, 0, -0.88, 0, t))
    elif name == "Reload":    # circular arrow
        d = union(arc(x, y, 0, 0, 0.55, t, 40, 320),
                  polygon(x, y, [(0.30, 0.42), (0.72, 0.62), (0.62, 0.15)]))
    elif name == "Switch":    # two opposing arrows
        d = union(segment(x, y, -0.6, 0.25, 0.45, 0.25, t), polygon(x, y, [(0.35, 0.47), (0.72, 0.25), (0.35, 0.03)]),
                  segment(x, y, 0.6, -0.25, -0.45, -0.25, t), polygon(x, y, [(-0.35, -0.03), (-0.72, -0.25), (-0.35, -0.47)]))
    elif name == "Holster":   # pistol grip sliding down into a holster pocket
        pocket = polygon(x, y, [(-0.42, 0.1), (0.42, 0.1), (0.3, -0.78), (-0.18, -0.78)])
        grip = polygon(x, y, [(-0.12, 0.05), (0.2, 0.05), (0.32, 0.62), (0.02, 0.66)])
        slide = box(x, y, -0.1, 0.62, 0.46, 0.09)
        d = union(subtract(pocket, box(x, y, 0, 0.14, 0.5, 0.06)), grip, slide)
        d = subtract(d, box(x, y, 0.0, -0.35, 0.22, 0.03))
    elif name == "Crouch":    # double chevron down
        d = union(segment(x, y, -0.5, 0.45, 0, 0.0, t), segment(x, y, 0, 0.0, 0.5, 0.45, t),
                  segment(x, y, -0.5, -0.05, 0, -0.5, t), segment(x, y, 0, -0.5, 0.5, -0.05, t))
    elif name == "Jump":      # double chevron up
        d = union(segment(x, y, -0.5, -0.45, 0, 0.0, t), segment(x, y, 0, 0.0, 0.5, -0.45, t),
                  segment(x, y, -0.5, 0.05, 0, 0.5, t), segment(x, y, 0, 0.5, 0.5, 0.05, t))
    elif name == "View":      # eye
        lens = np.maximum(circle(x, y, 0, -0.55, 0.85), circle(x, y, 0, 0.55, 0.85))
        d = union(np.abs(lens) - t / 2, circle(x, y, 0, 0, 0.17))
    elif name == "Look360":   # small eye inside a circular arrow: free look around the agent
        lens = np.maximum(circle(x, y, 0, -0.3, 0.48), circle(x, y, 0, 0.3, 0.48))
        eye = union(np.abs(lens) - t * 0.35, circle(x, y, 0, 0, 0.1))
        d = union(arc(x, y, 0, 0, 0.72, t * 0.8, 70, 380), polygon(x, y, [(0.06, 0.92), (0.38, 0.68), (0.02, 0.5)]), eye)
    elif name == "Pause":
        d = union(box(x, y, -0.22, 0, 0.1, 0.5, 0.04), box(x, y, 0.22, 0, 0.1, 0.5, 0.04))
    elif name == "Settings":  # gear
        ang = np.arctan2(y, x)
        r = np.hypot(x, y)
        teeth = 0.62 + 0.13 * np.clip(np.cos(ang * 8) * 3, -1, 1)
        d = subtract(r - teeth, circle(x, y, 0, 0, 0.26))
    elif name == "Back":
        d = union(segment(x, y, 0.6, 0, -0.45, 0, t), segment(x, y, -0.55, 0, -0.1, 0.42, t),
                  segment(x, y, -0.55, 0, -0.1, -0.42, t))
    elif name == "Lock":
        d = union(box(x, y, 0, -0.25, 0.45, 0.35, 0.08), arc(x, y, 0, 0.18, 0.28, t, 0, 180),
                  segment(x, y, 0.28, 0.18, 0.28, 0.05, t), segment(x, y, -0.28, 0.18, -0.28, 0.05, t))
        d = subtract(d, union(circle(x, y, 0, -0.18, 0.08), box(x, y, 0, -0.32, 0.03, 0.12)))
    elif name == "Star":
        pts = []
        for i in range(10):
            a = math.radians(90 + i * 36)
            rr = 0.82 if i % 2 == 0 else 0.36
            pts.append((rr * math.cos(a), rr * math.sin(a) - 0.04))
        d = polygon(x, y, pts)
    elif name == "Play":
        d = polygon(x, y, [(-0.35, 0.55), (0.6, 0), (-0.35, -0.55)])
    elif name == "Weapon":    # rifle side view
        d = union(box(x, y, 0.05, 0.12, 0.62, 0.09, 0.02),                       # body
                  box(x, y, 0.78, 0.15, 0.2, 0.035),                              # barrel
                  polygon(x, y, [(-0.55, 0.18), (-0.88, 0.1), (-0.88, -0.12), (-0.55, 0.02)]),  # stock
                  polygon(x, y, [(-0.15, 0.04), (-0.02, 0.04), (-0.1, -0.32), (-0.24, -0.32)]),  # grip
                  polygon(x, y, [(0.12, 0.04), (0.32, 0.04), (0.38, -0.38), (0.2, -0.4)]),      # magazine
                  box(x, y, 0.05, 0.27, 0.18, 0.03))                              # sight
    elif name == "Medkit":
        d = subtract(box(x, y, 0, -0.05, 0.78, 0.6, 0.12),
                     union(box(x, y, 0, -0.05, 0.12, 0.38), box(x, y, 0, -0.05, 0.38, 0.12)))
        d = union(d, subtract(box(x, y, 0, 0.62, 0.3, 0.12, 0.05), box(x, y, 0, 0.58, 0.18, 0.06)))
    elif name == "Ammo":      # three bullets
        parts = []
        for cx in (-0.42, 0, 0.42):
            parts += [box(x, y, cx, -0.3, 0.13, 0.35, 0.03),
                      polygon(x, y, [(cx - 0.13, 0.06), (cx + 0.13, 0.06), (cx + 0.07, 0.35), (cx, 0.48), (cx - 0.07, 0.35)])]
        d = union(*parts)
    elif name == "Map":       # folded map
        d = polygon(x, y, [(-0.8, 0.55), (-0.28, 0.72), (0.28, 0.55), (0.8, 0.72), (0.8, -0.55), (0.28, -0.72), (-0.28, -0.55), (-0.8, -0.72)])
        d = subtract(d, union(segment(x, y, -0.28, 0.6, -0.28, -0.45, 0.07), segment(x, y, 0.28, 0.45, 0.28, -0.6, 0.07)))
    elif name == "Arrow":     # player marker pointing up
        d = polygon(x, y, [(0, 0.85), (0.6, -0.7), (0, -0.38), (-0.6, -0.7)])
    elif name == "Objective": # diamond with centre
        diamond = polygon(x, y, [(0, 0.8), (0.8, 0), (0, -0.8), (-0.8, 0)])
        d = union(np.abs(diamond + 0.06) - 0.07, circle(x, y, 0, 0, 0.2))
    elif name == "Helipad":   # H in a ring
        d = union(ring(x, y, 0, 0, 0.78, 0.12), box(x, y, -0.27, 0, 0.07, 0.42), box(x, y, 0.27, 0, 0.07, 0.42), box(x, y, 0, 0, 0.27, 0.06))
    elif name == "Bag":       # backpack
        body = box(x, y, 0, -0.12, 0.55, 0.66, 0.22)
        d = union(subtract(body, box(x, y, 0, -0.38, 0.36, 0.2, 0.06)),
                  np.abs(box(x, y, 0, -0.38, 0.36, 0.2, 0.06)) - 0.04,
                  arc(x, y, 0, 0.56, 0.22, t * 0.8, 0, 180), box(x, y, 0, 0.22, 0.3, 0.035))
    elif name == "Helmet":    # combat helmet side view
        dome = subtract(circle(x, y, 0, -0.12, 0.72), box(x, y, 0, -0.62, 1.0, 0.5))
        d = union(dome, box(x, y, 0.12, -0.18, 0.82, 0.07, 0.04), segment(x, y, -0.35, -0.2, -0.2, -0.62, 0.06),
                  segment(x, y, -0.2, -0.62, 0.15, -0.62, 0.06))
        d = subtract(d, segment(x, y, -0.5, 0.12, 0.45, 0.12, 0.035))
    elif name == "Vest":      # body armour
        outline = polygon(x, y, [(-0.62, 0.55), (-0.28, 0.78), (-0.16, 0.5), (0.16, 0.5), (0.28, 0.78), (0.62, 0.55),
                                 (0.55, 0.1), (0.62, -0.78), (-0.62, -0.78), (-0.55, 0.1)])
        d = subtract(outline, union(box(x, y, -0.25, -0.38, 0.17, 0.17, 0.04), box(x, y, 0.25, -0.38, 0.17, 0.17, 0.04),
                                    segment(x, y, 0, 0.42, 0, -0.75, 0.03)))
    elif name == "Bandage":   # rolled bandage with cross
        d = subtract(box(x, y, 0, 0, 0.75, 0.32, 0.3), union(box(x, y, 0, 0, 0.06, 0.2), box(x, y, 0, 0, 0.2, 0.06)))
        d = union(d, segment(x, y, 0.75, -0.1, 0.92, -0.55, 0.12))
    elif name == "Drop":      # arrow down into a tray
        d = union(segment(x, y, 0, 0.75, 0, -0.15, t), polygon(x, y, [(-0.32, 0.0), (0.32, 0.0), (0, -0.4)]),
                  segment(x, y, -0.7, -0.35, -0.7, -0.72, t), segment(x, y, -0.7, -0.72, 0.7, -0.72, t),
                  segment(x, y, 0.7, -0.72, 0.7, -0.35, t))
    elif name == "Use":       # plus in a circle
        d = subtract(circle(x, y, 0, 0, 0.82), union(box(x, y, 0, 0, 0.12, 0.48, 0.03), box(x, y, 0, 0, 0.48, 0.12, 0.03)))
    elif name == "Bang":      # exclamation mark
        d = union(polygon(x, y, [(-0.17, 0.85), (0.17, 0.85), (0.1, -0.3), (-0.1, -0.3)]), circle(x, y, 0, -0.62, 0.15))
    elif name == "Eye":       # alert eye (solid)
        lens = np.maximum(circle(x, y, 0, -0.5, 0.9), circle(x, y, 0, 0.5, 0.9))
        d = subtract(lens, circle(x, y, 0, 0, 0.3))
        d = union(d, circle(x, y, 0, 0, 0.16))
    elif name == "HitArrow":  # damage direction marker (points up, sits on a ring)
        d = polygon(x, y, [(0, 0.95), (0.42, 0.55), (0.18, 0.6), (0, 0.72), (-0.18, 0.6), (-0.42, 0.55)])
    elif name == "Dot":
        d = circle(x, y, 0, 0, 0.55)
    else:
        raise ValueError(name)
    return layer(WHITE, alpha(d, n))


def main(root):
    print("[Veilstrike] UI art ->", root)
    B = os.path.join(root, "Art", "Branding")
    R = os.path.join(root, "Resources", "UI")

    # app icon: dark radial background + emblem
    n = 1024
    x, y = grid(n)
    r = np.hypot(x, y + 0.2)
    bg = DARK2[None, None] * (1.15 - 0.55 * np.clip(r, 0, 1.2)[..., None])
    icon_img = layer(bg, np.ones((n, n)))
    icon_img = over(icon_img, draw_emblem(n, scale=0.78))
    save_png(os.path.join(B, "AppIcon.png"), icon_img)
    # adaptive icon: the system masks to a circle/squircle, keep the emblem inside the safe zone (66%)
    a = 432
    xa, ya = grid(a)
    ra = np.hypot(xa, ya + 0.2)
    save_png(os.path.join(B, "AppIcon_Background.png"),
             layer(DARK2[None, None] * (1.15 - 0.55 * np.clip(ra, 0, 1.2)[..., None]), np.ones((a, a))))
    save_png(os.path.join(B, "AppIcon_Foreground.png"), draw_emblem(a, scale=0.55))

    save_png(os.path.join(R, "Logo_Emblem.png"), draw_emblem(1024, scale=0.85))
    save_png(os.path.join(R, "Logo_Studio.png"), draw_studio(1024))
    for name in ["Fire", "Aim", "Reload", "Switch", "Holster", "Crouch", "Jump", "View", "Pause", "Settings", "Back", "Lock", "Star", "Play",
                 "Weapon", "Medkit", "Ammo", "Map", "Arrow", "Objective", "Helipad", "Dot",
                 "Bag", "Helmet", "Vest", "Bandage", "Drop", "Use", "Bang", "Eye", "HitArrow", "Look360"]:
        save_png(os.path.join(R, f"Icon_{name}.png"), icon(256, name))

    # UI shapes (white, tinted in Unity)
    m = 256
    x, y = grid(m)
    save_png(os.path.join(R, "Circle.png"), layer(WHITE, alpha(circle(x, y, 0, 0, 0.96), m, 1.5)))
    save_png(os.path.join(R, "Ring.png"), layer(WHITE, alpha(ring(x, y, 0, 0, 0.9, 0.08), m, 1.5)))
    p = 128
    xp, yp = grid(p)
    save_png(os.path.join(R, "Panel.png"), layer(WHITE, alpha(box(xp, yp, 0, 0, 0.98, 0.98, 0.32), p, 1.5)))
    g = np.linspace(1, 0, 256)[:, None] * np.ones((256, 4))
    save_png(os.path.join(R, "Gradient.png"), layer(WHITE, g[..., 0].reshape(256, 4)) if False else
             layer(WHITE, np.repeat(np.linspace(0, 1, 256)[:, None], 4, axis=1)))
    xv, yv = grid(512)
    vig = np.clip((np.hypot(xv * 0.9, yv) - 0.55) / 0.75, 0, 1) ** 1.6
    save_png(os.path.join(R, "Vignette.png"), layer(np.zeros(3), vig))
    save_png(os.path.join(R, "VignetteWhite.png"), layer(WHITE, vig))   # tinted red for damage

    # blood splat (red, used for hit effects and decals): random blobs + droplets
    rng = np.random.default_rng(11)
    xb, yb = grid(256)
    d = circle(xb, yb, 0, 0, 0.32)
    for _ in range(14):
        a = rng.uniform(0, 2 * math.pi); r = rng.uniform(0.15, 0.55)
        d = union(d, circle(xb, yb, r * math.cos(a), r * math.sin(a), rng.uniform(0.08, 0.2)))
    for _ in range(22):
        a = rng.uniform(0, 2 * math.pi); r = rng.uniform(0.55, 0.9)
        d = union(d, circle(xb, yb, r * math.cos(a), r * math.sin(a), rng.uniform(0.015, 0.05)))
    shade = 0.75 + 0.25 * np.clip(-np.hypot(xb, yb) + 0.8, 0, 1)
    rgb = np.stack([0.42 * shade, 0.02 * shade, 0.02 * shade], -1)
    save_png(os.path.join(R, "BloodSplat.png"), np.concatenate([rgb, alpha(d, 256)[..., None]], -1))


if __name__ == "__main__":
    if "--only-icon" in sys.argv:   # e.g. --only-icon Holster: write one icon without touching the others
        name = sys.argv[sys.argv.index("--only-icon") + 1]
        out = os.path.join(sys.argv[1], "Resources", "UI") if os.path.isdir(os.path.join(sys.argv[1], "Resources")) else sys.argv[1]
        save_png(os.path.join(out, f"Icon_{name}.png"), icon(256, name))
    else:
        main(sys.argv[1] if len(sys.argv) > 1 else "out")
