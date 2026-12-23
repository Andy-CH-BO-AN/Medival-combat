#!/usr/bin/env python3
"""Draws the medieval town's 2 x 2 atlas of leafy oak sprays (original art, cut out by alpha).

  python3 scripts/gen-town-leaves.py      needs numpy, Pillow and scipy
"""
import pathlib

import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage as nd

OUT = pathlib.Path(__file__).resolve().parent.parent / 'medival_combat/Assets/_Project/Textures/MedievalTown/Foliage/T_Town_Leaves.png'
CELL, SCALE = 1024, 2  # drawn at twice the size
rng = np.random.default_rng(11)


def leaf(draw, x, y, angle, size, shade):
    """A small lobed leaf from its stalk at (x, y), with a paler midrib."""
    along = np.array([np.sin(angle), -np.cos(angle)])
    across = np.array([-along[1], along[0]])
    lean = rng.uniform(.55, 1)  # seen partly from the side
    t = np.linspace(0, 1, 15)
    half = .27 * np.sin(np.pi * np.clip(t * .94 + .03, 0, 1)) ** .7 * (1 + .24 * np.sin(t * 27)) * lean
    left = [tuple(np.array([x, y]) + (along * a + across * h) * size) for a, h in zip(t, half)]
    right = [tuple(np.array([x, y]) + (along * a - across * h) * size) for a, h in zip(t, half)]
    base = np.array([70, 88, 38]) * shade * (1 + rng.uniform(-.1, .1, 3))
    draw.polygon(left + right[::-1], fill=tuple(int(c) for c in base) + (255,))
    draw.polygon(left + [right[-1], right[0]], fill=tuple(int(c * .86) for c in base) + (255,))
    draw.line([(x, y), tuple(np.array([x, y]) + along * size * .9)], fill=tuple(int(c * 1.22) for c in base) + (255,), width=3)


def spray():
    size = CELL * SCALE
    picture = Image.new('RGBA', (size, size), (0, 0, 0, 0))
    draw = ImageDraw.Draw(picture)
    leaves = []

    def twig(x, y, angle, length, width, depth):
        steps = max(4, int(length / 62))
        for i in range(steps):
            t = i / steps
            angle += rng.normal(0, .1)
            nx, ny = x + np.sin(angle) * length / steps, y - np.cos(angle) * length / steps
            draw.line((x, y, nx, ny), fill=(74, 60, 42, 255), width=max(3, int(width * (1 - .8 * t))))
            x, y = nx, ny
            if depth > 0 and i > 0 and i % 2 == 0:
                side = 1 if i % 4 == 0 else -1
                twig(x, y, angle + side * rng.uniform(.55, 1.05), length * .55 * (1 - .55 * t), width * .55, depth - 1)
            if depth < 2:
                for side in (-1, 1):
                    if rng.random() < (.85 if depth == 0 else .4):
                        leaves.append((x, y, angle + side * rng.uniform(.4, 1.3), rng.uniform(80, 130)))
        for k in range(3):
            leaves.append((x, y, angle + rng.uniform(-.9, .9), rng.uniform(90, 140)))

    twig(size * .5, size * .985, rng.uniform(-.08, .08), size * .68, 26, 2)
    order = rng.permutation(len(leaves))
    for n, k in enumerate(order):  # the ones drawn first lie deeper, in shade
        x, y, a, s = leaves[k]
        if min(x, y, size - x, size - y) < 150:
            continue  # would be cut by the cell's edge
        leaf(draw, x, y, a, s, (.62 + .5 * n / len(order)) * rng.uniform(.88, 1.12))
    print(len(leaves), 'leaves')
    pixels = np.asarray(picture).copy()
    edge = 10 * SCALE
    pixels[:edge] = pixels[:, :edge] = pixels[:, -edge:] = 0
    return Image.fromarray(pixels).resize((CELL, CELL), Image.LANCZOS)


atlas = Image.new('RGBA', (CELL * 2, CELL * 2), (0, 0, 0, 0))
for i in range(4):
    atlas.paste(spray(), (i % 2 * CELL, i // 2 * CELL))
pixels = np.asarray(atlas).astype(float)
alpha, colour = pixels[..., 3], pixels[..., :3]
# The colour runs on past the cut edge, so the smaller mips show no dark rim.
near = nd.distance_transform_edt(alpha < 250, return_distances=False, return_indices=True)
colour = colour[near[0], near[1]]
Image.fromarray(np.dstack([colour, alpha]).round().clip(0, 255).astype('uint8')).save(OUT, optimize=True)
print('cover', (alpha > 128).mean().round(3))
