#!/usr/bin/env python3
"""Draws the open field's original textures: leaf sprays, distant grass tufts and bark.

Usage: python3 scripts/gen-field-textures.py <output folder>   (needs numpy)
The committed PNGs are in Assets/_Project/Textures/Field.

The leaves and tufts are drawn at about half brightness (in linear light): the Vegetation shader
multiplies them by two and by the material's colour. What is transparent keeps the plant's colour, so mipmaps do not
get a dark rim.
"""
import struct, sys, zlib
import numpy as np

out = sys.argv[1]
rng = np.random.default_rng(1066)


def save(name, rgba):
    a = (np.clip(rgba, 0, 1) * 255 + 0.5).astype(np.uint8)
    h, w, c = a.shape
    raw = b''.join(b'\0' + a[y].tobytes() for y in range(h))
    chunk = lambda k, d: struct.pack('>I', len(d)) + k + d + struct.pack('>I', zlib.crc32(k + d))
    with open(f'{out}/{name}', 'wb') as f:
        f.write(b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB', w, h, 8, 6 if c == 4 else 2, 0, 0, 0))
                + chunk(b'IDAT', zlib.compress(raw, 9)) + chunk(b'IEND', b''))


def over(img, y0, x0, colour, alpha):
    h, w = alpha.shape
    part = img[y0:y0 + h, x0:x0 + w]
    a = alpha[..., None]
    part[..., :3] = part[..., :3] * (1 - a) + colour * a
    part[..., 3:] = part[..., 3:] + (1 - part[..., 3:]) * a


def leaf(img, x, y, angle, length, colour):
    """A lobed oak leaf from its stem at (x, y), pointing along angle (y up in the maths, rows go down)."""
    S = img.shape[0]
    r = int(length * 1.1) + 2
    x0, x1, y0, y1 = max(0, int(x) - r), min(S, int(x) + r), max(0, int(y) - r), min(S, int(y) + r)
    if x1 <= x0 or y1 <= y0:
        return
    gy, gx = np.mgrid[y0:y1, x0:x1].astype(float)
    dx, dy = gx - x, -(gy - y)
    u = (dx * np.cos(angle) + dy * np.sin(angle)) / length
    v = (-dx * np.sin(angle) + dy * np.cos(angle)) / length
    t = np.clip(u, 0, 1)
    half = 0.27 * np.sin(np.pi * t ** 1.25) ** 0.8 * (1 + 0.2 * np.cos(t * 26))
    edge = (half - np.abs(v)) * length
    alpha = np.clip(edge + 0.5, 0, 1) * ((u > 0) & (u < 1))
    vein = np.exp(-(v * length / 1.6) ** 2) * 0.22
    ribs = 0.07 * np.cos((t * 7 - np.abs(v) * 6) * 2 * np.pi)
    side = np.where(v > 0, 0.07, -0.07)
    shade = (1 + vein + ribs + side)[..., None]
    over(img, y0, x0, np.clip(colour * shade, 0, 1), alpha)


def stick(img, a, b, w0, w1, colour):
    S = img.shape[0]
    a, b = np.array(a, float), np.array(b, float)
    gy, gx = np.mgrid[0:S, 0:S].astype(float)
    d = b - a
    t = np.clip(((gx - a[0]) * d[0] + (gy - a[1]) * d[1]) / (d @ d), 0, 1)
    dist = np.hypot(gx - a[0] - t * d[0], gy - a[1] - t * d[1])
    over(img, 0, 0, colour, np.clip(w0 + (w1 - w0) * t - dist + 0.5, 0, 1))


def leaves(S=512):
    sheet = np.zeros((S * 2, S * 2, 4))
    green = np.array([0.30, 0.37, 0.15])
    for cell in range(4):
        img = np.zeros((S, S, 4))
        img[..., :3] = green * 0.9
        twigs = []
        for k in range(7):
            start = np.array([S * 0.5, S * (0.98 - 0.09 * k)])
            angle = np.pi / 2 + (-1) ** (k + cell) * rng.uniform(0.45, 1.05) * (1 - k / 11)
            length = S * rng.uniform(0.30, 0.42) * (1 - 0.05 * k)
            twigs.append((start, angle, length))
        twigs.append((np.array([S * 0.5, S * 0.5]), np.pi / 2, S * 0.38))
        stick(img, (S * 0.5, S), (S * 0.5, S * 0.3), 5, 2, np.array([0.17, 0.13, 0.08]))
        todo = []
        for start, angle, length in twigs:
            tip = start + length * np.array([np.cos(angle), -np.sin(angle)])
            stick(img, start, tip, 3, 1.2, np.array([0.19, 0.15, 0.09]))
            for i in range(9):
                f = 0.12 + 0.88 * i / 8
                todo.append((start + (tip - start) * f, angle + (-1) ** i * rng.uniform(0.35, 1.0) * (1 - 0.6 * f), S * rng.uniform(0.10, 0.15)))
        rng.shuffle(todo)
        for n, (p, angle, length) in enumerate(todo):
            tone = 0.7 + 0.5 * n / len(todo) + rng.uniform(-0.1, 0.1)
            colour = green * tone * np.array([rng.uniform(0.9, 1.15), 1, rng.uniform(0.8, 1.1)])
            leaf(img, p[0], p[1], angle, length, colour)
        cy, cx = divmod(cell, 2)
        sheet[cy * S:(cy + 1) * S, cx * S:(cx + 1) * S] = img
    save('T_Field_Leaves.png', sheet)


def tufts(W=512, H=256):
    sheet = np.zeros((H, W * 2, 4))
    green = np.array([0.80, 0.81, 0.76])
    sheet[..., :3] = green * 0.9
    ys = np.arange(H)
    for cell in range(2):
        for n in range(150):
            tone = 0.6 + 0.5 * n / 150 + rng.uniform(-0.08, 0.08)
            root = W * (cell + rng.uniform(0.07, 0.93))
            tall = H * rng.uniform(0.45, 0.97)
            lean = rng.uniform(-0.35, 0.35) * tall
            wide = rng.uniform(3.2, 5.5)
            t = (H - ys) / tall
            on = t <= 1
            x = root + lean * np.clip(t, 0, 1) ** 2
            half = wide * (1 - np.clip(t, 0, 1) ** 1.8) + 0.4
            gx = np.arange(W * 2)[None, :]
            alpha = np.clip(half[:, None] - np.abs(gx - x[:, None]) + 0.5, 0, 1) * on[:, None]
            alpha *= (gx >= W * cell) & (gx < W * (cell + 1))
            shade = (0.68 + 0.42 * np.clip(t, 0, 1))[:, None, None]
            over(sheet, 0, 0, np.clip(green * tone * shade, 0, 1), alpha)
    save('T_Field_Tufts.png', sheet)


def bark(S=512):
    """Tileable: broken vertical ridges."""
    y, x = np.mgrid[0:S, 0:S] / S * 2 * np.pi
    wave = sum(a * np.sin(k * x + m * y + p) for k, m, a, p in
               [(1, 1, 0.9, 0.3), (2, -1, 0.7, 1.1), (1, 3, 0.35, 2.0), (3, 2, 0.35, 4.1), (2, 5, 0.22, 0.6)])
    ridge = np.abs(np.sin(9 * x + wave * 1.5)) ** 0.7
    cracks = np.abs(np.sin(6 * y + 1.8 * np.sin(4 * x + wave) + wave)) ** 0.25
    grain = np.real(np.fft.ifft2(np.fft.fft2(rng.standard_normal((S, S)))
                                 * np.exp(-(np.fft.fftfreq(S)[None, :] * 7) ** 2 - (np.fft.fftfreq(S)[:, None] * 40) ** 2)))
    height = 0.62 * ridge + 0.28 * cracks * ridge + 0.05 * grain / grain.std()
    height = (height - height.min()) / (height.max() - height.min())
    colour = np.array([0.24, 0.19, 0.14]) * (1 - height[..., None]) * 0.8 + np.array([0.52, 0.46, 0.38]) * height[..., None]
    save('T_Field_Bark_BaseColor.png', colour)
    gx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * 5
    gy = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) * 5
    n = np.dstack([-gx, gy, np.ones_like(gx)])
    save('T_Field_Bark_Normal.png', n / np.linalg.norm(n, axis=2, keepdims=True) * 0.5 + 0.5)


leaves()
tufts()
bark()
