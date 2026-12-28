#!/usr/bin/env python3
"""Makes the heavy war bow: Models/Weapons/HeavyBow/HeavyBow.obj and its three pictures.

    python3 scripts/gen-heavy-bow.py        needs numpy and Pillow

Metres, in the space of all bows (Combat/Bow.cs): the grip at the origin, limbs along Z, the shot along +Y. The string
is no part of it: the game ties it at STRING, so the limbs have to pass there. Everything lies on a middle line (y, z)
from the lower tip to the upper one, blackened and carved, with thorns where the limbs leave the grip and a scroll at
each end.
"""
import math
import pathlib

import numpy as np
from PIL import Image

OUT = pathlib.Path(__file__).resolve().parent.parent / "medival_combat/Assets/_Project/Models/Weapons/HeavyBow"
SIZE = 1024
STRING = (-0.151, 0.742)  # (y, |z|)
# Where each stuff lies in the picture: left, bottom, width, height (of 1).
TILES = {"carved": (0.0, 0.0, 0.5, 1.0), "horn": (0.5, 0.0, 0.25, 1.0), "leather": (0.75, 0.0, 0.25, 0.5), "silver": (0.75, 0.5, 0.25, 0.5)}
# The middle line of the upper half: z, y, half its width (X), half its depth. The lower half is the same, a little longer in the leg.
HALF = [
    (0.000, 0.000, 0.0150, 0.0185), (0.050, 0.000, 0.0150, 0.0180), (0.085, 0.003, 0.0185, 0.0225), (0.130, 0.004, 0.0165, 0.0190), (0.185, -0.004, 0.0175, 0.0165),
    (0.235, -0.021, 0.0190, 0.0180), (0.275, -0.038, 0.0215, 0.0210), (0.300, -0.047, 0.0180, 0.0120), (0.350, -0.039, 0.0215, 0.0145), (0.420, -0.034, 0.0230, 0.0160),
    (0.490, -0.045, 0.0220, 0.0140), (0.560, -0.074, 0.0195, 0.0115), (0.630, -0.112, 0.0160, 0.0090), (0.690, -0.141, 0.0135, 0.0090), (0.742, -0.153, 0.0120, 0.0095),
    (0.785, -0.146, 0.0135, 0.0110), (0.815, -0.125, 0.0160, 0.0130),
]


def smooth(knots, steps):
    """Catmull-Rom through the rows."""
    k = np.array(knots, float)
    k = np.vstack([2 * k[0] - k[1], k, 2 * k[-1] - k[-2]])
    out = []
    for i in range(1, len(k) - 2):
        for t in np.linspace(0, 1, steps, endpoint=False):
            a, b, c, d = k[i - 1:i + 3]
            out.append(0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
    return np.array(out + [k[-2]])


class Shape:
    def __init__(self):
        self.points, self.normals, self.uvs, self.faces = [], [], [], []

    def sweep(self, path, wide, deep, stuff, sides=20, power=1.0, repeat=1.0):
        """A skin round a line in space (n × 3), shut at both ends. wide: half along X or what is nearest to it; deep: half across."""
        path, n = np.asarray(path, float), len(path)
        wide, deep = np.broadcast_to(wide, n), np.broadcast_to(deep, n)
        way = np.gradient(path, axis=0)
        way /= np.linalg.norm(way, axis=1, keepdims=True)
        across = np.array([0, 0, 1.0]) if abs(way[0, 0]) > 0.9 else np.array([1.0, 0, 0])
        side = across - way * (way @ across)[:, None]
        side /= np.linalg.norm(side, axis=1, keepdims=True)
        up = np.cross(way, side)
        t = np.linspace(0, 2 * math.pi, sides + 1)
        c, s = (np.copysign(np.abs(f(t)) ** power, f(t)) for f in (np.cos, np.sin))
        at = path[:, None] + side[:, None] * (wide[:, None] * c)[..., None] + up[:, None] * (deep[:, None] * s)[..., None]
        ring = np.roll(at[:, :-1], -1, 1) - np.roll(at[:, :-1], 1, 1)
        normal = np.cross(ring, np.gradient(at, axis=0)[:, :-1])
        size = np.linalg.norm(normal, axis=2, keepdims=True)
        normal = np.where(size > 1e-12, normal / np.maximum(size, 1e-12), way[:, None])
        out = at[:, :-1] - path[:, None]
        normal *= np.where((normal * out).sum(2, keepdims=True) < 0, -1, 1)
        normal = np.concatenate([normal, normal[:, :1]], 1)
        left, bottom, w, h = TILES[stuff]
        along = np.r_[0, np.cumsum(np.linalg.norm(np.diff(path, axis=0), axis=1))]
        along = along / along[-1] * repeat
        first = len(self.points)
        for k in range(n):
            v = along[k] % 2  # there and back again, so that no triangle spans the whole tile
            v = 2 - v if v > 1 else v
            for i in range(sides + 1):
                self.points.append(at[k, i]), self.normals.append(normal[k, i])
                self.uvs.append((left + w * (0.03 + 0.94 * i / sides), bottom + h * (0.02 + 0.96 * v)))
        for k in range(n - 1):
            for i in range(sides):
                a, b = first + k * (sides + 1) + i, first + (k + 1) * (sides + 1) + i
                self.faces += [(a, b, b + 1), (a, b + 1, a + 1)]
        for end, sign in ((0, -1), (n - 1, 1)):
            f = len(self.points)
            self.points.append(path[end]), self.normals.append(way[end] * sign), self.uvs.append((left + w * 0.5, bottom + h * 0.5))
            for i in range(sides + 1):
                self.points.append(at[end, i]), self.normals.append(way[end] * sign)
                self.uvs.append((left + w * (0.5 + 0.2 * c[i]), bottom + h * (0.5 + 0.1 * s[i])))
            self.faces += [(f, f + 1 + i, f + 2 + i) for i in range(sides)]

    def write(self, path, name):
        lines = ["# scripts/gen-heavy-bow.py: limbs along z, shot along +y, grip at the origin, metres", f"o {name}"]
        lines += ["v %.6f %.6f %.6f" % tuple(p) for p in self.points]
        lines += ["vt %.5f %.5f" % tuple(u) for u in self.uvs]
        lines += ["vn %.4f %.4f %.4f" % tuple(n) for n in self.normals]
        for f in self.faces:
            a, b, c = (np.array(self.points[i]) for i in f)
            way = np.cross(b - a, c - a)
            if np.linalg.norm(way) < 1e-13:
                continue
            if way @ sum(self.normals[i] for i in f) < 0:
                f = f[::-1]
            lines.append("f " + " ".join(f"{i + 1}/{i + 1}/{i + 1}" for i in f))
        path.write_text("\n".join(lines) + "\n")
        print(path.name, len(self.points), "points", sum(l.startswith("f ") for l in lines), "triangles")


def bow():
    s = Shape()
    half = smooth(HALF, 3)
    lower = half[:0:-1] * (-1, 1, 1, 1)
    line = np.vstack([lower, half])
    z, y, wide, deep = line.T
    middle = np.stack([np.zeros_like(z), y, z], 1)
    s.sweep(middle, wide, deep, "carved", sides=16, power=0.8, repeat=4)

    def on(at):
        """The middle line at this height: where, which way it goes (up), and forwards from it; then its half width and depth."""
        i = min(max(int(np.argmin(np.abs(z - at))), 1), len(z) - 2)
        way = middle[i + 1] - middle[i - 1]
        way /= np.linalg.norm(way)
        return middle[i], way, np.array([0, way[2], -way[1]]), wide[i], deep[i]

    # The grip: leather, wound round and round, between two silver rings on each side.
    turns = np.linspace(-0.047, 0.047, 41)
    s.sweep(np.stack([np.zeros(41), np.zeros(41), turns], 1), 0.0163 + 0.0009 * np.abs(np.sin(turns * 330)), 0.0198 + 0.0009 * np.abs(np.sin(turns * 330)), "leather", sides=14, power=0.9)
    for ring in (-0.0515, 0.0515, -0.112, 0.112, -0.205, 0.205):
        p, way, _, w, d = on(ring)
        s.sweep([p + way * t for t in (-0.0055, -0.0035, 0, 0.0035, 0.0055)], w + np.array([0.0004, 0.0026, 0.0034, 0.0026, 0.0004]), d + np.array([0.0004, 0.0026, 0.0034, 0.0026, 0.0004]), "silver", sides=14, power=0.85)

    def thorn(root, tip, bow_out, thick, stuff="horn"):
        """A curved spike."""
        t = np.linspace(0, 1, 7)[:, None]
        line = root * (1 - t) ** 2 + (root + (tip - root) * 0.5 + bow_out) * 2 * t * (1 - t) + tip * t ** 2
        r = np.maximum(thick * (1 - t[:, 0]) ** 0.75, 0.0006)
        s.sweep(line, r * 0.8, r, stuff, sides=7)

    x = np.array([1.0, 0, 0])
    for sign in (-1, 1):
        # Where the limb leaves the grip: a big thorn towards the archer and a smaller one forwards.
        p, way, front, w, d = on(sign * 0.282)
        out = way * sign
        thorn(p - front * d * 0.3, p - front * 0.040 + out * 0.034, -front * 0.012 - out * 0.008, 0.0145)
        p, way, front, w, d = on(sign * 0.262)
        thorn(p + front * d * 0.3, p + front * 0.034 + way * sign * 0.026, front * 0.010 - way * sign * 0.006, 0.0125)
        # Scales along the back of the limb, each a step over the next: the scalloped edge.
        for n, at in enumerate(np.linspace(0.325, 0.665, 8)):
            p, way, front, w, d = on(sign * at)
            out, long, t = way * sign, 0.050 - 0.002 * n, np.linspace(0, 1, 6)[:, None]
            lift = d * 0.55 + (0.010 - 0.0006 * n) * t ** 1.6
            s.sweep(p + out * long * (t - 0.4) + front * lift, w * (0.92 - 0.75 * t[:, 0] ** 3), 0.0042 * (1 - 0.7 * t[:, 0] ** 2), "horn", sides=8)
        # A rib of silver down the belly of the limb.
        rib = [on(sign * at) for at in np.linspace(0.315, 0.700, 14)]
        s.sweep([p - f * d * 0.95 for p, _, f, _, d in rib], 0.0032, 0.0022, "silver", sides=6)
        # The cord the string hangs in: wound round where it is tied.
        for turn in range(4):
            p, way, _, w, d = on(sign * (STRING[1] - 0.009 + 0.006 * turn))
            s.sweep([p + way * t for t in (-0.003, -0.0015, 0.0015, 0.003)], w + np.array([0, 0.0018, 0.0018, 0]), d + np.array([0, 0.0018, 0.0018, 0]), "leather", sides=12)
        # The end rolls up forwards into a scroll, with claws round it.
        p, way, front, w, d = on(sign * 0.812)
        out, turn = way * sign, np.linspace(0, 1, 27)
        angle, radius = 2 * math.pi * 1.45 * turn, 0.031 * (1 - 0.72 * turn)
        eye = p + front * 0.031
        scroll = eye + (-front * np.cos(angle)[:, None] + out * np.sin(angle)[:, None]) * radius[:, None]
        s.sweep(scroll, 0.0175 + 0.004 * np.sin(math.pi * turn), 0.0125 * (1 - 0.55 * turn), "carved", sides=10, power=0.8, repeat=1)
        s.sweep([eye + x * t for t in (-0.0265, -0.0245, -0.019, 0.019, 0.0245, 0.0265)], [0.002, 0.007, 0.009, 0.009, 0.007, 0.002], [0.002, 0.007, 0.009, 0.009, 0.007, 0.002], "silver", sides=10)
        for a in (0.55, 1.35, 2.15, 2.95, 3.75):
            spoke = -front * math.cos(a) + out * math.sin(a)
            along = front * math.sin(a) + out * math.cos(a)
            for side in (-1, 1):
                root = eye + spoke * 0.030 + x * side * 0.010
                thorn(root, eye + spoke * 0.050 + along * 0.016 + x * side * 0.014, along * 0.001 + spoke * 0.005, 0.0082)
    return s


def noise(shape, seed, *scales):
    """Soft spots of several sizes that go on over the edges."""
    rng, h, w = np.random.default_rng(seed), *shape
    total = np.zeros(shape)
    for cells_y, cells_x, weight in scales:
        small = rng.normal(0, 1, (cells_y, cells_x))
        y, x = np.linspace(0, cells_y, h, endpoint=False), np.linspace(0, cells_x, w, endpoint=False)
        y0, x0 = y.astype(int), x.astype(int)
        fy, fx = (y - y0)[:, None], (x - x0)[None]
        fy, fx = fy * fy * (3 - 2 * fy), fx * fx * (3 - 2 * fx)
        pick = lambda dy, dx: small[np.ix_((y0 + dy) % cells_y, (x0 + dx) % cells_x)]
        total += weight * ((pick(0, 0) * (1 - fx) + pick(0, 1) * fx) * (1 - fy) + (pick(1, 0) * (1 - fx) + pick(1, 1) * fx) * fy)
    return total


def carving(h, w):
    """Vines in relief: rows of scrolls, each turned the other way than the one before. 0: cut away, 1: left standing."""
    y, x = np.mgrid[0:h, 0:w]
    cell = w / 8
    row, column = np.floor(y / cell), np.floor(x / cell)
    dy, dx = (y / cell) % 1 - 0.5, (x / cell) % 1 - 0.5
    hand = np.where((row + column) % 2 == 0, 1, -1)
    r = np.hypot(dx, dy)
    arm = np.cos(np.arctan2(dy, dx * hand) * 2 - r * 21)
    edge = np.clip((0.56 - r) * 8, 0, 1)
    return np.clip(arm * 1.1 + 0.5, 0, 1) * edge + (1 - edge) * 0.75


def pictures():
    colour, height = np.zeros((SIZE, SIZE, 3)), np.zeros((SIZE, SIZE))
    metal, gloss = np.zeros((SIZE, SIZE)), np.zeros((SIZE, SIZE))
    for k, (stuff, (left, bottom, wide, high)) in enumerate(TILES.items()):
        x0, y0, w, h = int(left * SIZE), int(bottom * SIZE), int(wide * SIZE), int(high * SIZE)
        put = np.s_[y0:y0 + h, x0:x0 + w]
        spots, fine = noise((h, w), k, (6, 3, 1), (17, 7, 0.6)), noise((h, w), 50 + k, (h // 4, w // 4, 1))
        if stuff == "carved":  # blackened iron, rubbed bright where the relief stands out
            cut = carving(h, w)
            base = (np.array([0.035, 0.033, 0.034]) + cut[..., None] * np.array([0.060, 0.056, 0.053])) * (1 + 0.16 * spots + 0.05 * fine)[..., None]
            m, s, b = 0.35 + 0.5 * cut, 0.32 + 0.24 * cut + 0.05 * spots, 3.5 * cut + 0.3 * fine
        elif stuff == "horn":
            grain = noise((h, w), 12, (5, w // 4, 1), (12, w // 8, 0.7))
            base = np.array([0.050, 0.044, 0.041]) * (1 + 0.28 * grain + 0.12 * spots)[..., None]
            m, s, b = 0.05, 0.52 + 0.05 * grain, 0.7 * grain
        elif stuff == "leather":
            base = np.array([0.075, 0.050, 0.040]) * (1 + 0.20 * spots + 0.12 * fine)[..., None]
            m, s, b = 0.0, 0.30 + 0.05 * spots, 1.2 * fine + 0.5 * spots
        else:
            base = np.array([0.20, 0.19, 0.185]) * (1 + 0.20 * spots + 0.06 * fine)[..., None]
            m, s, b = 1.0, 0.55 + 0.08 * spots, 0.4 * fine
        colour[put], metal[put], gloss[put], height[put] = np.clip(base, 0, 1), m, np.clip(s, 0.05, 0.9), b
    dy, dx = np.gradient(height)
    way = np.stack([-dx * 0.35, -dy * 0.35, np.ones_like(dx)], -1)
    way /= np.linalg.norm(way, axis=-1, keepdims=True)
    full = lambda a: (np.clip(a, 0, 1) * 255).round().astype(np.uint8)[::-1]
    opaque = np.ones((SIZE, SIZE, 1))
    # The colours above are as light is counted; a picture keeps them as they are seen.
    Image.fromarray(full(np.concatenate([colour ** (1 / 2.2), opaque], -1))).save(OUT / "HeavyBow_BaseColor.png")
    Image.fromarray(full(np.concatenate([way * 0.5 + 0.5, opaque], -1))).save(OUT / "HeavyBow_Normal.png")
    Image.fromarray(full(np.stack([metal, np.zeros_like(metal), np.zeros_like(metal), gloss], -1))).save(OUT / "HeavyBow_MetallicSmoothness.png")


if __name__ == "__main__":
    OUT.mkdir(parents=True, exist_ok=True)
    bow().write(OUT / "HeavyBow.obj", "HeavyBow")
    pictures()
