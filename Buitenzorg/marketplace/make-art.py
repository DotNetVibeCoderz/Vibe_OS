#!/usr/bin/env python3
"""The pictures of the official repository: icons (src/NAME/icon.png, 128 px) and the
wallpapers (src/kertas-*/package/WALLS/*.BMP, 960x600). Everything is drawn here,
from formulas: no photographs, nobody else's art. Needs Pillow and numpy.

  python marketplace/make-art.py [NAME...]
"""
import importlib.util
import math
import os
import sys

import numpy as np
from PIL import Image, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__))
SRC = os.path.join(HERE, "src")
spec = importlib.util.spec_from_file_location("icons", os.path.join(HERE, "..", "scripts", "make-icons.py"))
art = importlib.util.module_from_spec(spec)
spec.loader.exec_module(art)
W, H = 960, 600


def icon(img, name):
    path = os.path.join(SRC, name, "icon.png")
    img.convert("RGB").resize((128, 128), Image.LANCZOS).save(path, optimize=True)
    print("wrote", os.path.relpath(path), os.path.getsize(path))


def rgb(v):
    return np.array([(v >> 16) & 255, (v >> 8) & 255, v & 255], dtype=float)


def blend(a, b, t):
    t = np.clip(t, 0, 1)[..., None]
    return a * (1 - t) + b * t


def smooth(lo, hi, v):
    t = np.clip((v - lo) / (hi - lo), 0, 1)
    return t * t * (3 - 2 * t)


def noise(x, y, seed):
    """Value noise, one octave."""
    rng = np.random.default_rng(seed)
    table = rng.random((256, 256))
    xi, yi = np.floor(x).astype(int), np.floor(y).astype(int)
    fx, fy = x - xi, y - yi
    fx, fy = fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy)
    at = lambda dx, dy: table[(yi + dy) & 255, (xi + dx) & 255]
    return (at(0, 0) * (1 - fx) + at(1, 0) * fx) * (1 - fy) + (at(0, 1) * (1 - fx) + at(1, 1) * fx) * fy


def fractal(x, y, seed, octaves=4):
    total, size, amount = 0, 1.0, 0.5
    for i in range(octaves):
        total = total + noise(x * size, y * size, seed + i) * amount
        size, amount = size * 2, amount / 2
    return total


def grid(scale=2):
    w, h = W * scale, H * scale
    y, x = np.mgrid[0:h, 0:w]
    return (x + 0.5) / scale, (y + 0.5) / scale


def wallpaper(img, name, file):
    folder = os.path.join(SRC, name, "package", "WALLS")
    os.makedirs(folder, exist_ok=True)
    pic = Image.fromarray(np.clip(img, 0, 255).astype(np.uint8), "RGB").resize((W, H), Image.LANCZOS)
    pic.save(os.path.join(folder, file))
    icon(pic.crop((W // 2 - H // 2, 0, W // 2 + H // 2, H)), name)


def kawung():
    """Batik kawung: four petals meet at every crossing of a slanted grid, wax-cream on indigo."""
    x, y = grid()
    cell = 104.0
    # a petal lies on each edge of the slanted grid; fold everything onto one of them
    u, v = (x + y) / math.sqrt(2) / cell, (x - y) / math.sqrt(2) / cell
    cream, sogan, nila, dark = rgb(0xE9DCC0), rgb(0xA66E3B), rgb(0x27375F), rgb(0x0E1428)
    far = np.hypot((x - W * 0.80) / W, (y - H * 0.88) / H)
    ground = blend(np.broadcast_to(nila, x.shape + (3,)), dark, smooth(0.05, 1.0, far))
    weave = 0.03 * np.sin(x * 2.1) * np.sin(y * 2.1) + 0.05 * (fractal(x / 90, y / 90, 3) - 0.5)
    ground = ground * (1 + weave)[..., None]
    show = 1 - smooth(0.12, 1.02, far) * 0.93
    out = ground
    for a, b in ((u, v), (v, u)):
        # along the petal, and across it
        s, t = a - np.floor(a) - 0.5, b - np.round(b)
        r = np.hypot(s / 0.455, t / 0.235)
        petal = 1 - smooth(0.93, 0.985, r)
        ring = smooth(0.70, 0.74, r) * (1 - smooth(0.80, 0.84, r))
        seed = 1 - smooth(0.030, 0.042, np.hypot((np.abs(s) - 0.17) / 1.7, t))
        ink = blend(np.broadcast_to(cream, x.shape + (3,)), sogan, 0.30 * smooth(0.0, 1.0, r) + 0.85 * ring)
        ink = blend(ink, dark, seed)
        out = blend(out, ink, petal * show)
    # the little cross where four petals meet
    cu, cv = u - np.round(u), v - np.round(v)
    knot = 1 - smooth(0.035, 0.047, np.abs(cu) + np.abs(cv))
    out = blend(out, np.broadcast_to(sogan, x.shape + (3,)), knot * show)
    wallpaper(out, "kertas-kawung", "KAWUNG.BMP")


def sawah():
    """Rice terraces under the mountain, the water holding the morning sky."""
    x, y = grid()
    horizon = 236.0
    up = np.clip(y / horizon, 0, 1)
    sky = blend(np.broadcast_to(rgb(0x6FA2B8), x.shape + (3,)), rgb(0xF6D9A8), smooth(0.05, 1.0, up))
    sun = np.hypot((x - 690) / 1.0, (y - 196) / 0.92)
    sky = blend(sky, rgb(0xFFF3D2), np.exp(-(sun / 120.0) ** 2) * 0.75 + (1 - smooth(23, 26, sun)))
    cloud = fractal(x / 210, y / 34, 21)
    sky = blend(sky, rgb(0xFFF1DC), smooth(0.52, 0.80, cloud) * 0.5 * (1 - up * 0.4))
    # the mountain: two slopes that steepen towards the summit, and nearer ridges
    d = np.abs(x - 395 + 14 * np.sin(y / 23)) / 330.0
    top = 74 + 172 * np.power(np.clip(d, 0, 2), 0.72) + 12 * (fractal(x / 40, x * 0, 5) - 0.5)
    out = sky
    for line, color, mist in (
        (top, 0x5D8390, 0.55),
        (196 + 40 * (fractal(x / 130, x * 0, 31) - 0.5) * 2, 0x4A7575, 0.45),
        (216 + 34 * (fractal(x / 85, x * 0, 47) - 0.5) * 2, 0x35605A, 0.30),
    ):
        inside = smooth(0, 1.6, y - line)
        haze = smooth(120, horizon + 6, y) * mist
        body = blend(np.broadcast_to(rgb(color), x.shape + (3,)), rgb(0xF0DDBB), haze)
        out = blend(out, body, inside)
    # the fields: depth from the row, terraces = the steps of a smooth hill
    depth = 1.0 / np.clip((y - horizon) / (H - horizon), 0.012, 1)
    wx, wz = (x - W * 0.46) / W * depth * 5.2, depth * 1.9
    hill = fractal(wx * 0.26 + 9, wz * 0.40 + 4, 71, 2) * 11 + wz * 0.8 + 0.25 * wx
    step = hill - np.floor(hill)
    level = np.floor(hill)
    bank = 1 - smooth(0.17, 0.21, step)
    lip = smooth(0.17, 0.20, step) * (1 - smooth(0.22, 0.26, step))
    mirror = np.clip(1 - (y - horizon) / (H - horizon), 0, 1)
    water = blend(np.broadcast_to(rgb(0x7FB0B4), x.shape + (3,)), rgb(0xF8DDB0), 0.25 + 0.75 * smooth(0.1, 0.95, mirror))
    glint = np.exp(-(((x - 690) / (46 + (y - horizon) * 0.42)) ** 2)) * (0.5 + 0.5 * mirror)
    water = blend(water, rgb(0xFFF6DD), glint * 0.8)
    # some fields are planted: rows of young rice over the water
    planted = noise(level * 3.7, level * 1.9, 13) > 0.42
    rows = 0.5 + 0.5 * np.sin((wx * 5.0 + wz * 1.4) * math.pi)
    green = blend(np.broadcast_to(rgb(0x4F8F4A), x.shape + (3,)), rgb(0xA9C765), rows)
    field = np.where(planted[..., None], blend(water, green, 0.55 + 0.35 * rows), water)
    grass = blend(np.broadcast_to(rgb(0x2C5B34), x.shape + (3,)), rgb(0x6D9A48), step / 0.2)
    land = blend(field, grass, bank)
    land = blend(land, rgb(0xD9D789), lip * 0.75)
    land = land * (1 - 0.32 * smooth(0.45, 1.0, (y - horizon) / (H - horizon)))[..., None]
    land = blend(land, rgb(0xEAD9B4), 1 - smooth(4, 84, y - horizon))
    out = blend(out, land, smooth(horizon - 0.5, horizon + 1.5, y))
    wallpaper(out, "kertas-sawah", "SAWAH.BMP")


def congklak():
    img = art.background(0xC98B4E, 0x6A3E1D)
    plank = art.shape(lambda d: d.rounded_rectangle([90, 330, 934, 694], radius=170, fill=255))
    art.paint(img, plank, 0x9A6334, gloss=0.35)
    holes = [(300 + i * 141, y) for y in (430, 594) for i in range(4)]
    art.paint(img, art.shape(lambda d: [d.ellipse([x - 58, y - 58, x + 58, y + 58], fill=255) for x, y in holes]), 0x3B2110, shadow=False, gloss=0)
    art.paint(img, art.shape(lambda d: [d.rounded_rectangle([x, 420, x + 84, 604], radius=42, fill=255) for x in (126, 814)]), 0x3B2110, shadow=False, gloss=0)
    seeds = [(-22, -14), (20, -18), (0, 20), (-26, 22), (28, 18)]

    def pile(d):
        for i, (x, y) in enumerate(holes):
            for sx, sy in seeds[: 2 + i * 5 % 4]:
                d.ellipse([x + sx - 17, y + sy - 17, x + sx + 17, y + sy + 17], fill=255)

    art.paint(img, art.shape(pile), 0xF4E6C6, gloss=0.3, rim=False)
    icon(img, "congklak")


def fokus():
    img = art.background(0x24584A, 0x0D2A24)
    dots = [(512 + 340 * math.sin(i * math.pi / 12), 512 - 340 * math.cos(i * math.pi / 12), i) for i in range(24)]
    art.paint(img, art.shape(lambda d: [d.ellipse([x - 20, y - 20, x + 20, y + 20], fill=255) for x, y, i in dots if i < 7]), 0x3D7565, shadow=False, gloss=0, rim=False, flat=True)
    art.paint(img, art.shape(lambda d: [d.ellipse([x - 30, y - 30, x + 30, y + 30], fill=255) for x, y, i in dots if i >= 7]), 0xF3C969, gloss=0.3)
    art.paint(img, art.shape(lambda d: d.rounded_rectangle([498, 400, 526, 700], radius=14, fill=255)), 0x7CC4A4, gloss=0.2)
    for cx, turn, color in ((412, 38, 0x8ED08A), (612, -38, 0xB7E08C)):
        leaf = art.new_mask()
        ImageDraw.Draw(leaf).ellipse([cx - 62, 330, cx + 62, 570], fill=255)
        art.paint(img, leaf.rotate(turn, center=(cx, 470), resample=Image.BICUBIC), color, gloss=0.25)
    art.paint(img, art.shape(lambda d: d.rounded_rectangle([400, 688, 624, 720], radius=16, fill=255)), 0xB98A55, gloss=0.2)
    icon(img, "fokus")


def theme(name, top, bottom, body, title, accent, ink):
    """A theme's icon: its own window on its own desktop."""
    img = art.background(top, bottom)
    art.paint(img, art.shape(lambda d: d.rounded_rectangle([170, 230, 854, 800], radius=60, fill=255)), body, gloss=0.05)
    art.paint(img, art.shape(lambda d: (d.rounded_rectangle([170, 230, 854, 400], radius=60, fill=255), d.rectangle([170, 330, 854, 372], fill=255))), title, shadow=False, gloss=0.1, rim=False)
    art.paint(img, art.shape(lambda d: [d.rounded_rectangle([240, y, 240 + w, y + 38], radius=19, fill=255) for y, w in ((470, 430), (550, 340))]), ink, shadow=False, gloss=0, rim=False, flat=True)
    art.paint(img, art.shape(lambda d: d.rounded_rectangle([540, 650, 784, 744], radius=47, fill=255)), accent, shadow=False, gloss=0.25)
    icon(img, name)


def batik():
    theme("tema-batik", 0x1F2A50, 0x3A251B, 0x171A29, 0xA9713A, 0xD9A25A, 0xCDBF9F)


def kabut():
    theme("tema-kabut", 0xDCE5E8, 0x9FB6B7, 0xF7FAFA, 0xC3D3D4, 0x3F7D5C, 0x9BB0B0)


def model():
    """The icon of the language models: a leaf of text."""
    img = art.background(0x3B4F8F, 0x161F45)
    leaf = art.new_mask()
    ImageDraw.Draw(leaf).ellipse([330, 150, 694, 850], fill=255)
    art.paint(img, leaf.rotate(-28, center=(512, 512), resample=Image.BICUBIC), 0x9FD6B2, gloss=0.3)
    lines = art.new_mask()
    d = ImageDraw.Draw(lines)
    for y, a, b in ((330, 460, 590), (410, 420, 620), (490, 400, 640), (570, 410, 560), (650, 440, 600)):
        d.rounded_rectangle([a, y, b, y + 30], radius=15, fill=255)
    art.paint(img, lines.rotate(-28, center=(512, 512), resample=Image.BICUBIC), 0x2C5B48, shadow=False, gloss=0, rim=False, flat=True)
    art.paint(img, art.shape(lambda d: art.star4(d, 790, 260, 120)), 0xF3C969, gloss=0.3)
    icon(img, "model")


def terminal(top, bottom):
    """A terminal window; what stands in it is the package's own."""
    img = art.background(top, bottom)
    art.paint(img, art.shape(lambda d: d.rounded_rectangle([140, 200, 884, 824], radius=64, fill=255)), 0x121A17, gloss=0.08)
    for i, color in enumerate((0xE8735F, 0xF3C969, 0x7CC4A4)):
        art.paint(img, art.shape(lambda d, i=i: d.ellipse([204 + i * 62, 252, 244 + i * 62, 292], fill=255)), color, shadow=False, gloss=0, rim=False, flat=True)
    return img


def flat(img, color, fn):
    art.paint(img, art.shape(fn), color, shadow=False, gloss=0, rim=False, flat=True)


def etalase_spectre():
    """Bars of a chart."""
    img = terminal(0x3A5BA8, 0x14224A)
    for i, (w, color) in enumerate(((520, 0x7CC4A4), (400, 0xF3C969), (600, 0x6FA8DC), (270, 0xE8735F))):
        flat(img, color, lambda d, i=i, w=w: d.rounded_rectangle([212, 366 + i * 104, 212 + w, 434 + i * 104], radius=14, fill=255))
    icon(img, "etalase-spectre")


def etalase_pretty():
    """Words in colours, and how far it is."""
    img = terminal(0xB4567E, 0x3D1635)
    for y, words in ((372, ((170, 0xF08FB4), (260, 0xF3C969))), (460, ((300, 0x8FE0C0), (140, 0xC792EA))), (548, ((120, 0x6FA8DC), (330, 0xD8E2DA)))):
        x = 212
        for w, color in words:
            flat(img, color, lambda d, x=x, w=w, y=y: d.rounded_rectangle([x, y, x + w, y + 44], radius=22, fill=255))
            x += w + 34
    flat(img, 0x33403A, lambda d: d.rounded_rectangle([212, 676, 812, 740], radius=32, fill=255))
    flat(img, 0x7CC4A4, lambda d: d.rounded_rectangle([212, 676, 632, 740], radius=32, fill=255))
    icon(img, "etalase-pretty")


def etalase_razor():
    """A box with a button in it."""
    img = terminal(0x7A5BC4, 0x261A52)
    flat(img, 0xD8E2DA, lambda d: d.rounded_rectangle([212, 372, 812, 756], radius=36, outline=255, width=20))
    flat(img, 0x7CC4A4, lambda d: d.rounded_rectangle([286, 446, 620, 492], radius=22, fill=255))
    flat(img, 0x8E6CF0, lambda d: d.rounded_rectangle([286, 566, 606, 684], radius=26, fill=255))
    flat(img, 0xFFFFFF, lambda d: d.rounded_rectangle([346, 608, 546, 642], radius=17, fill=255))
    icon(img, "etalase-razor")


ALL = [congklak, fokus, batik, kabut, model, kawung, sawah, etalase_spectre, etalase_pretty, etalase_razor]

if __name__ == "__main__":
    want = set(sys.argv[1:])
    os.makedirs(os.path.join(SRC, "model"), exist_ok=True)
    for fn in ALL:
        if not want or fn.__name__ in want:
            fn()
