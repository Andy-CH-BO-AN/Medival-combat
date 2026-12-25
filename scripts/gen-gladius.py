#!/usr/bin/env python3
"""Makes the short sword that the people of the Roman city wear at their side, and its scabbard:
Models/Weapons/Gladius/Gladius.obj, GladiusScabbard.obj and the three pictures both share.

    python3 scripts/gen-gladius.py        needs numpy and Pillow

Metres. As with the other weapons the grip is at the origin and the blade goes along +Y, its edges along X.
The scabbard has the same origin: put both in one place and the sword is sheathed.
"""
import math
import pathlib

import numpy as np
from PIL import Image

OUT = pathlib.Path(__file__).resolve().parent.parent / "medival_combat/Assets/_Project/Models/Weapons/Gladius"
SIZE = 512
BLADE_FROM, BLADE_TO = 0.062, 0.60
# Where each stuff lies in the picture: left, bottom, width, height (of 1).
TILES = {"steel": (0.0, 0.0, 0.25, 1.0), "bone": (0.25, 0.0, 0.25, 0.5), "wood": (0.25, 0.5, 0.25, 0.5), "leather": (0.5, 0.0, 0.25, 1.0), "bronze": (0.75, 0.0, 0.25, 1.0)}
ROUND = 20


class Shape:
    def __init__(self):
        self.points, self.normals, self.uvs, self.faces = [], [], [], []

    def rings(self, rings, stuff, closed=(True, True), sharp=False):
        """A skin over rings of (height, half width along X, half depth along Z, squareness); u goes round, v along."""
        left, bottom, wide, high = TILES[stuff]
        lengths = np.r_[0, np.cumsum([math.dist(a[:3], b[:3]) for a, b in zip(rings, rings[1:])])]
        lengths /= max(lengths[-1], 1e-6)
        first, n = len(self.points), 4 if sharp else ROUND
        at = np.zeros((len(rings), n + 1, 3))
        for k, (y, a, b, *power) in enumerate(rings):
            for i in range(n + 1):
                t = 2 * math.pi * i / n
                c, s = math.cos(t), math.sin(t)
                p = power[0] if power else 1.0
                at[k, i] = a * math.copysign(abs(c) ** p, c), y, b * math.copysign(abs(s) ** p, s)
        if sharp:  # a blade: four flat faces, each with normals of its own
            for i in range(n):
                q = at[:, (i, i + 1)]
                f = len(self.points)
                for k in range(len(rings)):
                    for j in range(2):
                        along = q[min(k + 1, len(rings) - 1), j] - q[max(k - 1, 0), j]
                        across = q[k, 1] - q[k, 0] if np.linalg.norm(q[k, 1] - q[k, 0]) > 1e-6 else q[k - 1, 1] - q[k - 1, 0]
                        way = np.cross(along, across)
                        self.points.append(q[k, j]), self.normals.append(way / np.linalg.norm(way))
                        self.uvs.append((left + wide * (0.05 + 0.9 * abs(q[k, j][0]) / 0.03), bottom + high * (0.02 + 0.96 * lengths[k])))
                for k in range(len(rings) - 1):
                    a = f + 2 * k
                    self.faces += [(a, a + 2, a + 3), (a, a + 3, a + 1)]
            return
        for k in range(len(rings)):
            for i in range(n + 1):
                along = at[min(k + 1, len(rings) - 1), i] - at[max(k - 1, 0), i]
                across = at[k, (i + 1) % n if i < n else 1] - at[k, (i - 1) % n if i > 0 else n - 1]
                way = np.cross(along, across)
                size = np.linalg.norm(way)
                self.points.append(at[k, i])
                self.normals.append(way / size if size > 1e-9 else np.array([0, 1.0 if k else -1.0, 0]))
                self.uvs.append((left + wide * (0.04 + 0.92 * i / n), bottom + high * (0.02 + 0.96 * lengths[k])))
        for k in range(len(rings) - 1):
            for i in range(n):
                a, b = first + k * (n + 1) + i, first + (k + 1) * (n + 1) + i
                self.faces += [(a, b, b + 1), (a, b + 1, a + 1)]
        for end, shut in zip((0, len(rings) - 1), closed):
            if shut:
                f = len(self.points)
                up = np.array([0, 1.0 if end else -1.0, 0])
                self.points.append(at[end].mean(0)), self.normals.append(up), self.uvs.append((left + wide * 0.5, bottom + high * 0.5))
                for i in range(n + 1):
                    self.points.append(at[end, i]), self.normals.append(up)
                    self.uvs.append((left + wide * (0.5 + 0.4 * math.cos(2 * math.pi * i / n)), bottom + high * (0.5 + 0.1 * math.sin(2 * math.pi * i / n))))
                for i in range(n):
                    self.faces.append((f, f + 2 + i, f + 1 + i) if end else (f, f + 1 + i, f + 2 + i))

    def write(self, path, name):
        lines = [f"# scripts/gen-gladius.py", f"o {name}"]
        lines += ["v %.6f %.6f %.6f" % tuple(p) for p in self.points]
        lines += ["vt %.5f %.5f" % tuple(u) for u in self.uvs]
        lines += ["vn %.4f %.4f %.4f" % tuple(n) for n in self.normals]
        for f in self.faces:
            a, b, c = (np.array(self.points[i]) for i in f)
            way = np.cross(b - a, c - a)
            if np.linalg.norm(way) < 1e-12:
                continue
            if way @ sum(self.normals[i] for i in f) < 0:
                f = f[::-1]
            lines.append("f " + " ".join(f"{i + 1}/{i + 1}/{i + 1}" for i in f))
        path.write_text("\n".join(lines) + "\n")
        print(path.name, len(self.points), "points", sum(l.startswith("f ") for l in lines), "triangles")


def sword():
    s = Shape()
    # The blade: nearly straight edges, a long point.
    blade = [(BLADE_FROM, 0.0255, 0.0042), (0.16, 0.0235, 0.0040), (0.30, 0.0230, 0.0038), (0.42, 0.0245, 0.0036), (0.475, 0.0235, 0.0034), (0.53, 0.0165, 0.0030), (0.575, 0.0075, 0.0022), (BLADE_TO, 0.0004, 0.0004)]
    s.rings(blade, "steel", sharp=True)
    s.rings([(0.0655, 0.034, 0.0165, 0.8), (0.0695, 0.034, 0.0165, 0.8)], "bronze")
    s.rings([(0.044, 0.026, 0.0165, 0.8), (0.047, 0.034, 0.0195, 0.8), (0.058, 0.037, 0.0205, 0.8), (0.0655, 0.036, 0.0195, 0.8)], "wood")
    grip = []
    for i in range(33):  # four hollows for the fingers
        y = -0.046 + 0.091 * i / 32
        swell = 0.5 - 0.5 * math.cos(2 * math.pi * 4 * i / 32)
        grip.append((y, 0.0135 - 0.0028 * swell, 0.0118 - 0.0022 * swell))
    s.rings(grip, "bone", closed=(False, False))
    ball = [(-0.071 + 0.027 * math.sin(a), max(0.0012, 0.029 * math.cos(a)), max(0.0012, 0.0225 * math.cos(a))) for a in np.linspace(-math.pi / 2, math.pi / 2, 13)]
    s.rings(ball, "wood")
    s.rings([(-0.1035, 0.0012, 0.0012), (-0.1025, 0.0045, 0.0045), (-0.097, 0.0055, 0.0055)], "bronze")
    return s


def scabbard():
    s = Shape()
    s.rings([(0.0705, 0.0310, 0.0098, 0.75), (0.30, 0.0290, 0.0092, 0.75), (0.47, 0.0295, 0.0088, 0.75), (0.545, 0.0215, 0.0080, 0.8), (0.605, 0.0075, 0.0065)], "leather")
    s.rings([(0.0700, 0.0335, 0.0122, 0.75), (0.0720, 0.0345, 0.0130, 0.75), (0.112, 0.0335, 0.0124, 0.75), (0.114, 0.0318, 0.0105, 0.75)], "bronze")
    for y in (0.150, 0.262):
        s.rings([(y, 0.0318, 0.0106, 0.75), (y + 0.002, 0.0334, 0.0122, 0.75), (y + 0.010, 0.0334, 0.0122, 0.75), (y + 0.012, 0.0318, 0.0106, 0.75)], "bronze")
    s.rings([(0.500, 0.0285, 0.0102, 0.8), (0.503, 0.0290, 0.0110, 0.8), (0.548, 0.0225, 0.0098, 0.85), (0.600, 0.0098, 0.0082)], "bronze", closed=(False, True))
    s.rings([(0.598, 0.0060, 0.0060), (0.606, 0.0105, 0.0105), (0.616, 0.0105, 0.0105), (0.624, 0.0040, 0.0040)], "bronze")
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


def pictures():
    colour, height = np.zeros((SIZE, SIZE, 3)), np.zeros((SIZE, SIZE))
    metal, smooth = np.zeros((SIZE, SIZE)), np.zeros((SIZE, SIZE))
    for k, (stuff, (left, bottom, wide, high)) in enumerate(TILES.items()):
        x0, y0, w, h = int(left * SIZE), int(bottom * SIZE), int(wide * SIZE), int(high * SIZE)
        put = np.s_[y0:y0 + h, x0:x0 + w]
        spots, fine = noise((h, w), k, (6, 3, 1), (17, 7, 0.6)), noise((h, w), 50 + k, (h // 4, w // 4, 1))
        if stuff == "steel":  # ground lengthways, a little stained
            lines = noise((h, w), 9, (8, w // 2, 1))
            base = np.array([0.62, 0.62, 0.61]) * (1 + 0.05 * lines + 0.06 * spots)[..., None]
            m, s, b = 1.0, 0.70 - 0.07 * np.abs(spots) - 0.04 * np.abs(lines), 0.25 * lines
        elif stuff == "bone":
            base = np.array([0.74, 0.66, 0.50]) * (1 + 0.07 * spots + 0.04 * fine)[..., None]
            m, s, b = 0.0, 0.46 + 0.05 * spots, 0.3 * fine
        elif stuff == "wood":
            grain = noise((h, w), 12, (4, w // 3, 1), (9, w // 6, 0.7))
            base = np.array([0.30, 0.17, 0.09]) * (1 + 0.22 * grain + 0.08 * spots)[..., None]
            m, s, b = 0.0, 0.42 + 0.04 * grain, 0.8 * grain
        elif stuff == "leather":
            base = np.array([0.34, 0.13, 0.08]) * (1 + 0.16 * spots + 0.10 * fine)[..., None]
            m, s, b = 0.0, 0.34 + 0.06 * spots, 1.2 * fine + 0.5 * spots
        else:
            base = np.array([0.72, 0.50, 0.24]) * (1 + 0.12 * spots + 0.05 * fine)[..., None]
            m, s, b = 1.0, 0.62 + 0.08 * spots, 0.35 * fine
        colour[put], metal[put], smooth[put], height[put] = np.clip(base, 0, 1), m, np.clip(s, 0.05, 0.9), b
    dy, dx = np.gradient(height)
    way = np.stack([-dx * 0.35, -dy * 0.35, np.ones_like(dx)], -1)
    way /= np.linalg.norm(way, axis=-1, keepdims=True)
    full = lambda a: (np.clip(a, 0, 1) * 255).round().astype(np.uint8)[::-1]
    opaque = np.ones((SIZE, SIZE, 1))
    Image.fromarray(full(np.concatenate([colour, opaque], -1))).save(OUT / "Gladius_BaseColor.png")
    Image.fromarray(full(np.concatenate([way * 0.5 + 0.5, opaque], -1))).save(OUT / "Gladius_Normal.png")
    Image.fromarray(full(np.stack([metal, np.zeros_like(metal), np.zeros_like(metal), smooth], -1))).save(OUT / "Gladius_MetallicSmoothness.png")


if __name__ == "__main__":
    OUT.mkdir(parents=True, exist_ok=True)
    sword().write(OUT / "Gladius.obj", "Gladius")
    scabbard().write(OUT / "GladiusScabbard.obj", "GladiusScabbard")
    pictures()
