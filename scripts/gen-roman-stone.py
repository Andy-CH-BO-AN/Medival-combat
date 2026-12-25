#!/usr/bin/env python3
"""Draws the Roman stonework of the colosseum and the city round it: original art, made from tiling noise only.

    python3 scripts/gen-roman-stone.py [output folder]        needs numpy and Pillow

It writes six sets to medival_combat/Assets/_Project/Textures/Colosseum/<Name>/ (base colour,
OpenGL normal, and URP's metallic/smoothness with the smoothness in alpha), each a tile of
<size> metres:

    Ashlar      2.4 m  squared travertine blocks in courses of 0.6 m, for walls
    Travertine  3.2 m  the same stone in long slabs, an upright joint now and then: seats, copings
    Veined      2.0 m  white marble with grey veins, no joints: columns, panels, the Imperial box
    Brick       1.2 m  thin Roman bricks in thick mortar: vaults and passages
    Stucco      5.4 m  limewashed plaster, stained and hair-cracked, down to the brick here and there: houses
    Basalt      3.2 m  the many-cornered dark slabs of a Roman street, worn round at the edges

The same seed gives the same pictures.
"""
import pathlib
import sys

import numpy as np
from PIL import Image

OUT = pathlib.Path(sys.argv[1]) if len(sys.argv) > 1 else pathlib.Path(__file__).resolve().parent.parent / "medival_combat/Assets/_Project/Textures/Colosseum"


def noise(rng, n, cells_x, cells_y, octaves=4, fall=0.5):
    """Tiling value noise in 0..1 (mean about 0.5); cells are counted across the tile."""
    total, weight, amount = np.zeros((n, n)), 0.0, 1.0
    for _ in range(octaves):
        cx, cy = min(int(cells_x), n // 2), min(int(cells_y), n // 2)
        grid = rng.random((cy, cx))
        x, y = np.arange(n) * cx / n, np.arange(n) * cy / n
        x0, y0 = x.astype(int), y.astype(int)
        fx, fy = x - x0, y - y0
        fx, fy = fx * fx * (3 - 2 * fx), (fy * fy * (3 - 2 * fy))[:, None]
        x1, y1 = (x0 + 1) % cx, (y0 + 1) % cy
        top = grid[np.ix_(y0, x0)] * (1 - fx) + grid[np.ix_(y0, x1)] * fx
        low = grid[np.ix_(y1, x0)] * (1 - fx) + grid[np.ix_(y1, x1)] * fx
        total += amount * (top * (1 - fy) + low * fy)
        weight += amount
        amount *= fall
        cells_x, cells_y = cells_x * 2, cells_y * 2
    return total / weight


def step(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def warp(image, dx, dy):
    """The image read dx, dy pixels away (nearest is enough at these sizes)."""
    n = image.shape[0]
    y, x = np.mgrid[0:n, 0:n]
    return image[(y + dy.astype(int)) % n, (x + dx.astype(int)) % n]


def travertine(rng, n, metres):
    """
    Height (m) and tone of the bare stone: beds lying flat, hardly to be seen, with the small holes it is known for.
    Long dark holes in strong bands look like the grain of a plank as soon as someone stands before them.
    """
    beds = noise(rng, n, 5 * metres, 16 * metres, 4, 0.6)
    beds = warp(beds, np.zeros((n, n)), (noise(rng, n, 4, 4, 3) - 0.5) * n * 0.06)
    grain = noise(rng, n, 80 * metres, 90 * metres, 2)
    where = noise(rng, n, 3 * metres, 7 * metres, 3)
    holes = step(0.68, 0.78, noise(rng, n, 30 * metres, 62 * metres, 2)) * step(0.46, 0.64, where)
    small = step(0.72, 0.82, noise(rng, n, 80 * metres, 110 * metres, 2)) * 0.6
    holes = np.maximum(holes, small * step(0.35, 0.6, where))
    cloud = noise(rng, n, 3 * metres, 3 * metres, 4, 0.55)
    height = (beds - 0.5) * 0.0007 + (grain - 0.5) * 0.0006 - holes * 0.0022
    tone = 1 + (beds - 0.5) * 0.11 + (cloud - 0.5) * 0.16 + (grain - 0.5) * 0.09 - holes * 0.24
    return height, tone, holes


def mottled(rng, n, metres):
    """Weather over the whole tile: grey bloom and warm stains."""
    return noise(rng, n, 1.5 * metres, 1.5 * metres, 5, 0.55), noise(rng, n, 1.2 * metres, 2.5 * metres, 4)


def colour(tone, tint, grey, warm, bloom=0.22, stain=0.16):
    c = np.array(tint)[None, None, :] * tone[..., None]
    grey, warm = step(0.45, 0.75, grey)[..., None] * bloom, step(0.5, 0.8, warm)[..., None] * stain
    c = c * (1 - grey) + (c.mean(-1, keepdims=True) * np.array([0.80, 0.79, 0.76])) * grey
    return c * (1 - warm * (1 - np.array([1.0, 0.86, 0.66])))


def write(name, metres, base, height, smooth):
    n = height.shape[0]
    folder = OUT / name
    folder.mkdir(parents=True, exist_ok=True)
    Image.fromarray((np.clip(base, 0, 1) * 255 + 0.5).astype("uint8")).save(folder / f"T_{name}_BaseColor.jpg", quality=92)
    metre = n / metres
    dx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * 0.5 * metre
    dy = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) * 0.5 * metre
    normal = np.dstack([-dx, dy, np.ones_like(dx)])  # rows run down the picture, V up it
    normal /= np.linalg.norm(normal, axis=-1, keepdims=True)
    Image.fromarray(((normal * 0.5 + 0.5) * 255 + 0.5).astype("uint8")).save(folder / f"T_{name}_Normal.jpg", quality=93)
    alpha = (np.clip(smooth, 0, 1) * 63 + 0.5).astype("uint8") * 4  # 64 levels: half the file, no seen difference
    zero = np.zeros_like(alpha)
    Image.fromarray(np.dstack([zero, zero, zero, alpha])).save(folder / f"T_{name}_MetallicSmoothness.png", optimize=True)
    print(name, "mean colour", (base.reshape(-1, 3).mean(0) * 255).round().astype(int), "smoothness", round(float(smooth.mean()), 2))


def blocks(rng, n, metres, courses, lengths, joint, wear):
    """Courses of blocks: how far each pixel is into its joint (1 in the joint), and each block's number."""
    y, x = np.mgrid[0:n, 0:n] * (metres / n)
    tall = metres / courses
    wobble = (noise(rng, n, 10 * metres, 10 * metres, 3) - 0.5) * wear
    wobble2 = (noise(rng, n, 10 * metres, 10 * metres, 3) - 0.5) * wear
    y, x = (y + wobble) % metres, (x + wobble2) % metres
    row = np.minimum((y / tall).astype(int), courses - 1)
    from_bed = np.minimum(y - row * tall, (row + 1) * tall - y)
    number, from_end = np.zeros((n, n), int), np.full((n, n), 9.0)
    count = 0
    for r in range(courses):
        cuts = lengths(rng, r)
        start = rng.random() * metres if len(cuts) > 1 or courses > 1 else 0.0
        at = (x - start) % metres
        edges = np.concatenate([[0], np.cumsum(cuts) / np.sum(cuts) * metres])
        i = np.clip(np.searchsorted(edges, at, side="right") - 1, 0, len(cuts) - 1)
        end = np.minimum(at - edges[i], edges[i + 1] - at)
        here = row == r
        number[here] = (i + count)[here]
        from_end[here] = end[here]
        count += len(cuts)
    near = np.minimum(from_bed, from_end)
    return 1 - step(joint * 0.5, joint * 1.6, near), near, number, count


def ashlar(n=2048, metres=2.4):
    rng = np.random.default_rng(80)
    height, tone, holes = travertine(rng, n, metres)
    joint, near, number, count = blocks(rng, n, metres, 4, lambda r, i: r.uniform(0.75, 1.35, 2), 0.0055, 0.012)
    chips = step(0.62, 0.74, noise(rng, n, 16 * metres, 16 * metres, 3)) * step(0.045, 0.0, near)
    level, depth = rng.uniform(0.86, 1.08, count), rng.uniform(-0.002, 0.002, count)
    grey, warm = mottled(rng, n, metres)
    grey = np.clip(grey + (rng.random(count) - 0.5)[number] * 0.25, 0, 1)
    rough = noise(rng, n, 14 * metres, 14 * metres, 3)
    tone = tone * level[number] * (1 - 0.52 * joint) * (1 - 0.18 * chips) * (0.92 + 0.08 * step(0.0, 0.05, near))
    height = height + depth[number] - joint * 0.008 - chips * 0.006 + (rough - 0.5) * 0.0022
    base = colour(tone, (0.79, 0.745, 0.67), grey, warm, stain=0.11)
    write("Ashlar", metres, base, height, 0.30 - 0.16 * holes - 0.18 * joint + (grey - 0.5) * 0.1)


def slabs(n=2048, metres=3.2):
    rng = np.random.default_rng(81)
    height, tone, holes = travertine(rng, n, metres)
    joint, near, number, count = blocks(rng, n, metres, 1, lambda r, i: np.array([1.0, 1.3, 0.9]), 0.005, 0.010)
    # One course only: its bed joints are the tile's own edges, so take the upright ones alone.
    y, x = np.mgrid[0:n, 0:n] * (metres / n)
    cuts = np.array([0.0, 1.05, 2.35, 3.2])
    bent = (x + (noise(rng, n, 24, 24, 3) - 0.5) * 0.012) % metres
    i = np.clip(np.searchsorted(cuts, bent, side="right") - 1, 0, 2)
    near = np.minimum(bent - cuts[i], cuts[i + 1] - bent)
    joint = 1 - step(0.0025, 0.008, near)
    chips = step(0.6, 0.72, noise(rng, n, 50, 50, 3)) * step(0.04, 0.0, near)
    grey, warm = mottled(rng, n, metres)
    worn = noise(rng, n, 5, 5, 4)
    tone = tone * np.array([1.0, 0.93, 1.05])[i] * (1 - 0.5 * joint) * (1 - 0.15 * chips) * (0.94 + 0.12 * worn)
    height = height * 0.8 - joint * 0.007 - chips * 0.005 + (worn - 0.5) * 0.004
    base = colour(tone, (0.81, 0.77, 0.70), grey, warm, bloom=0.26, stain=0.11)
    write("Travertine", metres, base, height, 0.34 - 0.18 * holes - 0.2 * joint + (worn - 0.5) * 0.15)


def veined(n=1024, metres=2.0):
    rng = np.random.default_rng(82)
    veins = np.zeros((n, n))
    for cells, width, strength in ((4, 0.10, 0.55), (6, 0.08, 0.5), (9, 0.09, 0.4), (14, 0.10, 0.3)):
        # Each set runs mostly one way, bent by a slower noise, and fades in and out along its length.
        bend = (noise(rng, n, 4, 4, 5) - 0.5) * n * 0.4
        ridge = 1 - np.abs(warp(noise(rng, n, cells, max(2, cells // 2), 2), bend, bend * 0.6) * 2 - 1)
        veins = np.maximum(veins, step(1 - width, 1.0, ridge) * strength * step(0.35, 0.7, noise(rng, n, 5, 5, 3)))
    cloud = noise(rng, n, 5, 5, 5, 0.6)
    tone = 0.87 + (cloud - 0.5) * 0.22
    base = np.array([0.985, 0.965, 0.925])[None, None, :] * tone[..., None]
    v = veins[..., None]
    base = base * (1 - 0.75 * v) + np.array([0.42, 0.43, 0.46]) * 0.75 * v
    scratch = noise(rng, n, 200, 200, 2)
    write("Veined", metres, base, (scratch - 0.5) * 0.0002 - veins * 0.0003, 0.62 + (cloud - 0.5) * 0.25 - 0.1 * veins)


def brick(n=1024, metres=1.2):
    rng = np.random.default_rng(83)
    joint, near, number, count = blocks(rng, n, metres, 20, lambda r, i: r.uniform(0.22, 0.34, 4), 0.0068, 0.006)
    level, hue = rng.uniform(0.72, 1.12, count), rng.random(count)
    sandy = noise(rng, n, 130, 130, 2)
    grey, warm = mottled(rng, n, metres)
    clay = np.array([0.60, 0.36, 0.245]) * (1 - hue[number][..., None]) + np.array([0.66, 0.47, 0.32]) * hue[number][..., None]
    clay = clay * (level[number] * (0.85 + 0.3 * warm))[..., None] * (0.88 + 0.24 * sandy[..., None])
    mortar = np.array([0.64, 0.565, 0.455]) * (0.82 + 0.3 * sandy[..., None])
    base = clay * (1 - joint[..., None]) + mortar * joint[..., None]
    lime = step(0.55, 0.8, grey)[..., None] * 0.35
    base = base * (1 - lime) + np.array([0.62, 0.58, 0.51]) * lime
    write("Brick", metres, base, -joint * 0.0045 + rng.uniform(-0.0012, 0.0012, count)[number] + (sandy - 0.5) * 0.001, 0.12 + 0.1 * (1 - joint))


def stucco(n=2048, metres=5.4):
    rng = np.random.default_rng(84)
    grey, warm = mottled(rng, n, metres)
    trowel = noise(rng, n, 5 * metres, 4 * metres, 4, 0.55)
    grain = noise(rng, n, 90 * metres, 90 * metres, 2)
    ridge = 1 - np.abs(noise(rng, n, 9, 9, 5, 0.6) * 2 - 1)
    cracks = step(0.985, 1.0, ridge) * step(0.5, 0.68, noise(rng, n, 4, 4, 3))
    # Scabs where the top coat has come away: a duller, sandier coat below, its edge standing up a little.
    scab = noise(rng, n, 8, 8, 6, 0.6)
    bare = step(0.725, 0.745, scab)
    rim = step(0.70, 0.725, scab) * (1 - bare)
    tone = 1 + (trowel - 0.5) * 0.16 + (grain - 0.5) * 0.08
    base = colour(tone, (0.95, 0.925, 0.87), grey, warm, bloom=0.20, stain=0.30)
    under = colour(0.92 + (grain - 0.5) * 0.5 + (trowel - 0.5) * 0.3, (0.70, 0.585, 0.455), grey, warm)
    base = base * (1 - bare[..., None]) + under * bare[..., None]
    base = base * (1 - 0.38 * cracks - 0.10 * rim)[..., None]
    height = (trowel - 0.5) * 0.006 + (grain - 0.5) * 0.0009 - bare * 0.006 - cracks * 0.003
    write("Stucco", metres, base, height, 0.16 - 0.08 * bare + (trowel - 0.5) * 0.1)


def basalt(n=2048, metres=3.2):
    rng = np.random.default_rng(85)
    # Corners of the pattern on a loose grid, wrapped round the tile; each slab is what lies nearest to one of them.
    across = 6
    seeds = np.array([((i + 0.5 * (j % 2) + rng.uniform(-0.3, 0.3)) / across, (j + rng.uniform(-0.3, 0.3)) / across) for j in range(across) for i in range(across)]) % 1.0
    y, x = np.mgrid[0:n, 0:n] / n
    x = x + (noise(rng, n, 9, 9, 4) - 0.5) * 0.03
    y = y + (noise(rng, n, 9, 9, 4) - 0.5) * 0.03
    first, second, number = np.full((n, n), 9.0), np.full((n, n), 9.0), np.zeros((n, n), int)
    for k, (sx, sy) in enumerate(seeds):
        dx, dy = (x - sx + 0.5) % 1 - 0.5, (y - sy + 0.5) % 1 - 0.5
        far = np.sqrt(dx * dx + dy * dy)
        closer = far < first
        second = np.where(closer, first, np.minimum(second, far))
        number = np.where(closer, k, number)
        first = np.where(closer, far, first)
    edge = (second - first) * metres * 0.5  # about the metres to the joint
    joint = 1 - step(0.008, 0.022, edge)
    crown = step(0.0, 0.16, edge)  # worn round
    pock = noise(rng, n, 60 * metres, 60 * metres, 2)
    worn = noise(rng, n, 4 * metres, 4 * metres, 4)
    grey, warm = mottled(rng, n, metres)
    level = rng.uniform(0.80, 1.18, len(seeds))[number]
    stone = np.array([0.43, 0.42, 0.405])[None, None, :] * (level * (0.80 + 0.22 * crown) * (0.86 + 0.28 * worn) * (0.93 + 0.14 * pock))[..., None]
    dust = (step(0.42, 0.75, warm) * 0.45 * (1 - 0.5 * crown))[..., None]
    stone = stone * (1 - dust) + np.array([0.62, 0.55, 0.45]) * dust
    dirt = np.array([0.36, 0.305, 0.235]) * (0.8 + 0.4 * pock[..., None])
    base = stone * (1 - joint[..., None]) + dirt * joint[..., None]
    tilt = rng.uniform(-0.003, 0.003, len(seeds))[number]
    height = crown * 0.014 - joint * 0.010 + tilt + (pock - 0.5) * 0.0016 + (worn - 0.5) * 0.004
    write("Basalt", metres, base, height, 0.20 + 0.26 * crown * (1 - joint) + (worn - 0.5) * 0.2 - 0.12 * dust[..., 0])


if __name__ == "__main__":
    for draw in (ashlar, slabs, veined, brick, stucco, basalt):
        draw()
