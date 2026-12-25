"""Women's faces: where the bones and the flesh move, and what the skin shows. Measures of VillagerWoman."""

import numpy as np
from scipy.ndimage import gaussian_filter

EYE = (0.032, -0.088, 1.577)
CORNER = (0.024, -0.097, 1.508)
LIPS = (0, -0.114, 1.511)
NOSE = (0, -0.129, 1.540)
ROOT = (0, -0.107, 1.579)
CHIN = (0, -0.095, 1.475)
CHEEK = (0.052, -0.072, 1.530)
BONE = (0.055, -0.070, 1.556)
JAW = (0.052, -0.030, 1.488)
BROW = (0.030, -0.102, 1.595)
INNER = (0.014, -0.107, 1.594)
OUTER = (0.052, -0.084, 1.594)
HOLLOW = (0.045, -0.080, 1.512)
FOREHEAD = (0, -0.100, 1.625)
NECK = (0, -0.05, 1.44)
WING = (0.014, -0.112, 1.535)


def both(c, d, r):
    return [(c, d, r), ((-c[0], c[1], c[2]), (-d[0], d[1], d[2]), r)]


def size(c, k, r):
    return [(c, k, r), ((-c[0], c[1], c[2]), k, r)]


SOFT = (
    both(CORNER, (0.001, -0.001, 0.0055), 0.009)
    + both(INNER, (-0.001, 0.003, 0.005), 0.011)
    + both(OUTER, (0, 0.001, 0.002), 0.012)
    + size(EYE, 1.10, 0.017)
    + both(HOLLOW, (0.002, -0.004, 0), 0.016)
    + [(LIPS, (0, -0.0025, 0), 0.010)]
)


def bigger(m, k):
    return [(c, (1 + (d - 1) * k if np.isscalar(d) else tuple(np.array(d) * k)), r) for c, d, r in m]


FACES = {
    "mother": SOFT
    + both(CHEEK, (0.007, -0.007, -0.001), 0.022)
    + both(JAW, (0.007, -0.003, -0.003), 0.022)
    + [(CHIN, (0, 0.002, 0.004), 0.016), (NOSE, (0, 0.004, 0.003), 0.011)]
    + both(WING, (0.003, 0, 0), 0.008)
    + both(CORNER, (0.003, 0.001, 0.004), 0.010),
    "girl": SOFT
    + both(JAW, (-0.007, -0.002, 0.003), 0.022)
    + [(CHIN, (0, 0.001, 0.006), 0.016), (NOSE, (0, 0.006, 0.005), 0.011), (LIPS, (0, -0.002, 0), 0.010)]
    + size(EYE, 1.13, 0.017)
    + both(CHEEK, (0.002, -0.004, 0.003), 0.018)
    + both(CORNER, (-0.001, 0, 0.002), 0.010),
    "grandmother": SOFT
    + both(HOLLOW, (-0.006, 0.006, 0), 0.014)
    + both(JAW, (0.003, -0.004, -0.008), 0.018)
    + [(CHIN, (0, -0.004, -0.003), 0.014), (NOSE, (0, -0.004, -0.007), 0.011), (LIPS, (0, 0.006, 0), 0.012)]
    + both(BONE, (0.002, -0.004, 0), 0.013)
    + both(OUTER, (0, 0, -0.006), 0.014)
    + size(EYE, 0.90, 0.016)
    + both(CORNER, (0.002, 0.001, 0.002), 0.010),
    "narrow": SOFT
    + both(BONE, (-0.004, -0.001, 0.002), 0.020)
    + both(JAW, (-0.006, 0, -0.004), 0.022)
    + [(CHIN, (0, -0.004, -0.010), 0.020), (NOSE, (0, -0.006, -0.003), 0.012), (ROOT, (0, -0.006, 0), 0.012)]
    + both(BROW, (0, -0.001, 0.003), 0.014)
    + both(LIPS, (0, 0, -0.003), 0.014),
    "heart": SOFT
    + both(BONE, (0.006, -0.003, 0.002), 0.018)
    + both(JAW, (-0.009, 0, 0.002), 0.022)
    + [(CHIN, (0, -0.003, 0.001), 0.013), (NOSE, (0, 0.002, 0.004), 0.011), (LIPS, (0, -0.003, 0), 0.011)]
    + both(EYE, (0.002, 0, 0.001), 0.018),
    "broad": SOFT
    + both(JAW, (0.009, -0.002, 0), 0.024)
    + both(CHEEK, (0.004, -0.003, 0), 0.022)
    + both(WING, (0.005, -0.001, 0), 0.009)
    + [(NOSE, (0, 0.003, -0.001), 0.012), (CHIN, (0, -0.003, -0.002), 0.020), (FOREHEAD, (0, -0.003, 0), 0.03)]
    + size(EYE, 0.98, 0.017)
    + size(LIPS, 1.12, 0.018),
    "weathered": bigger(SOFT, 0.6)
    + both(BONE, (0.005, -0.005, 0.001), 0.016)
    + both(HOLLOW, (-0.004, 0.005, 0), 0.014)
    + both(JAW, (0.004, -0.002, -0.002), 0.020)
    + [(CHIN, (0, -0.005, -0.004), 0.016), (NOSE, (0, -0.004, 0.001), 0.012), (ROOT, (0, -0.004, 0), 0.010)]
    + both(BROW, (0, -0.003, -0.003), 0.012),
}


def move(V, ops):
    X = V.copy()
    for c, d, r in ops:
        c = np.asarray(c, float)
        w = np.exp(-((V - c) ** 2).sum(1) / (2 * r * r))[:, None]
        X += (V - c) * (d - 1) * w if np.isscalar(d) else np.asarray(d, float) * w
    return X


# --- the skin, painted in the face's own place of the picture (thousandths of its upper left quarter, chin up)
def skin(pic, tone=(1, 1, 1), lips=(1, 1, 1), blush=0.0, freckles=0, brows=(1, 1, 1), brow_more=0.0, iris=None, age=0.0, tan=0.0, seed=0):
    p = pic.copy()
    n = len(p) // 2
    g = np.random.default_rng(seed)
    q = p[:n, :n, :3]
    y, x = np.mgrid[0:n, 0:n] * 1000 / n
    blob = lambda a, b, rx, ry=None: np.exp(-(((x - a) / rx) ** 2) - ((y - b) / (ry or rx)) ** 2)
    lum = q.max(2)
    bare = np.clip((lum - 0.30) / 0.2, 0, 1)
    face = (y > 640) & (x < 500)
    q *= 1 + (np.array(tone) - 1) * bare[..., None]
    l = (blob(250, 775, 44, 17) ** 0.5 > 0.62) * 1.0
    l = gaussian_filter(l, 3)[..., None]
    q *= 1 + (np.array(lips) - 1) * l
    for a in (145, 355):
        q *= 1 + blob(a, 808, 48, 38)[..., None] * blush * np.array((0.03, -0.09, -0.08))
    q *= 1 + blob(250, 815, 22, 16)[..., None] * blush * np.array((0.02, -0.06, -0.05))
    t = blob(250, 830, 150, 60)[..., None] * tan
    q *= 1 - t * np.array((0.10, 0.22, 0.30))
    for a in (192, 308):
        b = np.clip(blob(a, 885, 42, 12) * 1.4, 0, 1)
        d = np.clip((0.62 - lum) / 0.25, 0, 1) * b
        q *= 1 + (np.array(brows) - 1) * d[..., None]
        if brow_more:
            q *= 1 - brow_more * (blob(a, 886, 34, 5.5)[..., None])
    if freckles:
        m = np.zeros((n, n))
        k = int(freckles)
        for a, b, s in zip(g.normal(250, 75, k), g.normal(832, 24, k), g.uniform(0.3, 1.2, k)):
            i, j = int(b * n / 1000), int(a * n / 1000)
            if 0 < i < n and 0 < j < n:
                m[i, j] += s
        m = gaussian_filter(m, 1.0) * 2.6
        q *= 1 - np.clip(m, 0, 0.24)[..., None] * np.array((0.55, 0.85, 1)) * face[..., None]
    if age:
        m = np.zeros((n, n))
        k = n / 1000

        def line(P, w=1.0):
            P = np.array(P, float)
            t = np.linspace(0, 1, 160)
            B = np.array([(1 - a) ** 2 * P[0] + 2 * a * (1 - a) * P[1] + a * a * P[2] for a in t])
            np.add.at(m, ((B[:, 1] * k).astype(int), (B[:, 0] * k).astype(int)), w * np.sin(t * np.pi) ** 0.6)

        for s in (-1, 1):
            X = lambda a: 250 + s * a
            line([(X(30), 822), (X(52), 800), (X(56), 768)], 1.3)
            line([(X(48), 770), (X(54), 758), (X(52), 742)], 0.8)
            for a in (-9, 0, 9):
                line([(X(98), 860 + a * 0.4), (X(112), 860 + a), (X(128), 862 + a * 2)], 0.7)
            line([(X(44), 850), (X(66), 842), (X(90), 850)], 1.0)
            line([(X(48), 842), (X(68), 834), (X(88), 842)], 0.5)
            line([(X(6), 872), (X(8), 884), (X(7), 898)], 0.9)
        for a in (905, 918, 930):
            line([(175, a + 4), (250, a + g.uniform(-5, 3)), (325, a + 4)], 0.8)
        for a in (712, 694):
            line([(150, a), (250, a + 9), (350, a)], 0.8)
        m = gaussian_filter(m, 1.5 * k)
        m /= m.max()
        q *= 1 - age * m[..., None] * np.array((0.38, 0.50, 0.52))
        sp = gaussian_filter(g.normal(size=(n, n)), 7)
        q *= 1 - age * 0.10 * np.clip(sp / sp.std(), 0, 2)[..., None] * face[..., None]
    if iris is not None:
        for b in (850, 950):
            r = np.hypot(x - 550, y - b)
            w = np.clip((21 - r) / 3, 0, 1)[..., None]
            c = q.mean(2, keepdims=True)
            q[:] = q * (1 - w) + w * np.clip(c * (0.45 + 0.5 * np.array(iris)) * 0.86, 0, 1)
        for b in (850, 950):
            w = np.clip((46 - np.hypot(x - 550, y - b)) / 12, 0, 1)[..., None] * np.clip((np.hypot(x - 550, y - b) - 19) / 4, 0, 1)[..., None]
            q[:] = q * (1 - w * 0.25) + w * 0.25 * np.array((0.66, 0.62, 0.58))
    p[:n, :n, :3] = np.clip(q, 0, 1)
    return p


SKINS = {
    "mother": dict(tone=(1.02, 0.98, 0.95), lips=(0.97, 0.88, 0.88), blush=0.40, brows=(1.1, 0.9, 0.75), iris=(1.25, 0.95, 0.65), seed=1),
    "girl": dict(tone=(1.06, 1.05, 1.04), lips=(1.0, 0.88, 0.89), blush=0.32, freckles=130, brows=(1.7, 1.45, 1.2), iris=(0.75, 1.05, 1.35), seed=2),
    "grandmother": dict(tone=(1.0, 0.97, 0.95), lips=(0.92, 0.86, 0.88), blush=0.16, brows=(2.2, 2.3, 2.4), iris=(0.9, 1.0, 1.1), age=1.0, seed=3),
    "narrow": dict(
        tone=(0.90, 0.83, 0.76), lips=(0.93, 0.82, 0.81), blush=0.06, brows=(0.6, 0.55, 0.5), brow_more=0.45, iris=(0.95, 0.62, 0.38), tan=0.4, seed=4
    ),
    "heart": dict(tone=(1.07, 1.05, 1.03), lips=(0.99, 0.86, 0.87), blush=0.28, freckles=60, brows=(1.8, 1.45, 1.1), iris=(0.65, 1.0, 1.4), seed=5),
    "broad": dict(
        tone=(1.0, 0.95, 0.90), lips=(0.97, 0.86, 0.85), blush=0.36, brows=(1.0, 0.75, 0.55), brow_more=0.2, iris=(0.9, 1.1, 0.7), age=0.25, seed=6
    ),
    "weathered": dict(
        tone=(0.96, 0.90, 0.84),
        lips=(0.92, 0.86, 0.85),
        blush=0.10,
        brows=(1.7, 1.6, 1.5),
        iris=(0.7, 0.95, 1.2),
        age=0.75,
        tan=0.45,
        freckles=50,
        seed=7,
    ),
}
