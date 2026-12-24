#!/usr/bin/env python3
"""Draws a spruce branch (original art, cut out by alpha).

  python3 scripts/gen-spruce-branch.py          under snow, for the Viking town
  python3 scripts/gen-spruce-branch.py --bare   green, for the fortress

Needs numpy, Pillow and scipy.
"""
import pathlib
import sys

import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage as nd

BARE = '--bare' in sys.argv
OUT = pathlib.Path(__file__).resolve().parent.parent / 'medival_combat/Assets/_Project/Textures' / (
    'MedievalTown/Foliage/T_Town_Spruce.png' if BARE else 'VikingTown/Conifer/T_Conifer_Branch.png')
W = 1024
rng = np.random.default_rng(5)
picture = Image.new('RGBA', (W, W), (0, 0, 0, 0))
draw = ImageDraw.Draw(picture)


def twig(x, y, angle, length, width, depth):
    """A stem with needles on both sides, and smaller twigs along it."""
    steps = int(length / 5)
    px, py = x, y
    for i in range(steps):
        t = i / steps
        bent = angle + 0.12 * np.sin(i * 0.25 + x)
        nx, ny = px + 5 * np.sin(bent), py - 5 * np.cos(bent)
        draw.line((px, py, nx, ny), fill=(62, 46, 34, 255), width=max(2, int(width * (1 - t))))
        if depth > 0 or t > 0.05:
            for side in (-1, 1):
                for _ in range(2):
                    needle = (26 if depth == 0 else 22) * (1 - 0.55 * t) * rng.uniform(.7, 1.15)
                    b = bent + side * rng.uniform(.55, 1.0)
                    g = rng.uniform(.6, 1.15)
                    draw.line((px, py, px + needle * np.sin(b), py - needle * np.cos(b)), fill=(int(44 * g), int(66 * g), int(46 * g), 255), width=3)
        if depth > 0 and i % 7 == 3 and t < .93:
            for side in (-1, 1):
                twig(px, py, bent + side * rng.uniform(.75, .95), length * .46 * (1 - t) ** .75 * rng.uniform(.85, 1.1) + 26, width * .5, depth - 1)
        px, py = nx, ny


def noise(sigma):
    n = nd.gaussian_filter(rng.standard_normal((W, W)), sigma)
    return n / n.std()


twig(W / 2, W - 6, 0, W * .93, 16, 1)
pixels = np.asarray(picture).astype(float)
alpha, colour = pixels[..., 3] / 255, pixels[..., :3]

if BARE:
    # Fuller, and lighter towards the tips where the needles are young.
    drawn = nd.distance_transform_edt(alpha <= .5, return_distances=False, return_indices=True)
    colour = colour[drawn[0], drawn[1]]
    alpha = np.maximum(alpha, (nd.gaussian_filter(alpha, 3) > .3) * 1.)
    colour *= (1.45 + .12 * noise(30) + .5 * np.linspace(1, 0, W)[:, None])[..., None]

# Snow lies in clumps where the needles are dense.
dense, clumps, fine = nd.gaussian_filter(alpha, 14), noise(16), noise(4)
snow = np.clip((dense - .52 + .13 * clumps + .05 * fine) * 5, 0, 1) * (not BARE)
shade = np.clip(.80 + .06 * fine + .12 * (nd.gaussian_filter(snow, 3) - nd.shift(nd.gaussian_filter(snow, 8), (6, 0))), .5, 1)[..., None]
colour = colour * (1 - snow[..., None]) + np.array([226, 233, 242]) * shade * snow[..., None]
alpha = np.maximum(alpha, (snow > .25) * 1.)

# The colour runs on past the cut edge, so the smaller mips show no dark rim.
near = nd.distance_transform_edt(alpha <= .5, return_distances=False, return_indices=True)
colour = colour[near[0], near[1]]
alpha[:8] = alpha[-1:] = 0
alpha[:, :8] = alpha[:, -8:] = 0
Image.fromarray(np.dstack([colour, alpha * 255]).clip(0, 255).astype('uint8')).save(OUT)
print(OUT)
