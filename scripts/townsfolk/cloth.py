"""Pictures of stuff: each is [colour h,w,4 , normal h,w,4]. Undyed: a dye multiplies them. One tile is garb.TILE metres."""

import numpy as np
from scipy.ndimage import gaussian_filter, map_coordinates

N = 1024


def noise(n, cell, seed=0, ax=None):
    q = np.random.default_rng(seed).normal(size=(n, n))
    s = (cell, cell) if ax is None else ax
    a = gaussian_filter(q, s, mode="wrap")
    return a / a.std()


def slope(h):
    return np.sqrt((((np.roll(h, -1, 1) - np.roll(h, 1, 1)) / 2) ** 2 + ((np.roll(h, 1, 0) - np.roll(h, -1, 0)) / 2) ** 2).mean())


def relief(*parts):
    """heights added up, each made as steep as asked: (heights, rms slope)"""
    return sum(h * (k / max(slope(h), 1e-9)) for h, k in parts)


def normals(h):
    dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) / 2
    dy = (np.roll(h, 1, 0) - np.roll(h, -1, 0)) / 2  # y up
    v = np.dstack([-dx, -dy, np.ones_like(h)])
    v /= np.linalg.norm(v, axis=2, keepdims=True)
    return np.dstack([v * 0.5 + 0.5, np.ones_like(h)]).astype(np.float32)


def warp(a, by, seed):
    y, x = np.mgrid[0:N, 0:N].astype(float)
    return map_coordinates(a, [y + by * noise(N, 50, seed), x + by * noise(N, 50, seed + 1)], order=1, mode="grid-wrap")


def creases(seed, along=60, across=19, sharp=1.6):
    """soft folds that run down the cloth, broken by shorter ones across them"""
    r = lambda a, b, s: np.clip(1 - np.abs(warp(noise(N, 0, s, (a, b)), 14, s + 5)) * 0.9, 0, 1) ** sharp
    return r(along, across, seed) + 0.6 * r(across * 1.5, along * 0.55, seed + 20) + 0.35 * r(12, 9, seed + 30)


def stuff(rgb, h, shade):
    c = np.clip(np.array(rgb)[None, None] * (1 + shade[..., None]), 0, 1)
    return [np.dstack([c, np.ones(h.shape)]).astype(np.float32), normals(h)]


def woven(rgb, seed, fold, thread=0.10, rough=0.09, mottled=0.05, **o):
    f = creases(seed, **o)
    f = (f - f.mean()) / f.std()
    t = noise(N, 0, seed, (0.8, 5)) + noise(N, 0, seed + 1, (5, 0.8))
    b = noise(N, 34, seed + 2)
    m = noise(N, 6, seed + 3)
    return stuff(rgb, relief((f, fold), (t, thread), (m, rough), (b, 0.05)), np.clip(f, -1.6, 1.8) * 0.055 + t * 0.035 + b * mottled + m * 0.03)


def wool(seed=1):
    return woven((0.66, 0.65, 0.63), seed, 0.20, 0.12, 0.10)


def linen(seed=11):
    return woven((0.74, 0.72, 0.67), seed, 0.24, 0.07, 0.05, 0.035, along=46, across=12)


def homespun(seed=15):
    return woven((0.53, 0.47, 0.38), seed, 0.17, 0.15, 0.14, 0.07)


def felt(seed=41):
    return woven((0.66, 0.65, 0.63), seed, 0.09, 0.05, 0.15, 0.06)


def leather(seed=21):
    a = np.abs(noise(N, 3, seed))
    b = noise(N, 14, seed + 1)
    c = noise(N, 60, seed + 2)
    f = creases(seed, 30, 24)
    f = (f - f.mean()) / f.std()
    return stuff((0.34, 0.235, 0.15), relief((-a, 0.16), (b, 0.10), (f, 0.14)), -a * 0.07 + b * 0.055 + c * 0.07 + f * 0.05)


def fur(seed=31, length=26):
    """strands that run down the picture"""
    a = noise(N, 0, seed, (length * 0.8, 1.5))
    b = noise(N, 0, seed + 1, (length * 1.2, 3.6))
    c = noise(N, 0, seed + 4, (30, 18))
    w = np.clip(a * 0.6 + b * 0.7, -2.2, 2.2)
    return stuff((0.40, 0.315, 0.235), relief((a, 0.35), (b, 0.30), (c, 0.10)), w * 0.16 + c * 0.08)


def hair(seed=51):
    a = noise(N, 0, seed, (90, 1.2))
    b = noise(N, 0, seed + 1, (150, 2.6))
    w = a * 0.5 + b * 0.6
    return stuff((0.56, 0.54, 0.52), relief((a, 0.30), (b, 0.34)), w * 0.10)


def straw(seed=61):
    y, x = np.mgrid[0:N, 0:N]
    k = 32
    p = (x // k + y // k) % 2
    s = np.where(p, np.sin(x * np.pi * 2 / k * 2), np.sin(y * np.pi * 2 / k * 2))
    n1 = noise(N, 2, seed)
    c = noise(N, 40, seed + 1)
    return stuff((0.70, 0.58, 0.36), relief((s, 0.30), (n1, 0.10), (c, 0.05)), s * 0.12 + n1 * 0.05 + c * 0.06)


def bead(seed=71):
    n = noise(N, 20, seed)
    return stuff((0.62, 0.30, 0.12), relief((n, 0.03)), noise(N, 3, seed) * 0.05)


def bronze(seed=81):
    a = noise(N, 5, seed)
    return stuff((0.55, 0.40, 0.20), relief((a, 0.12)), a * 0.06)


def wood(seed=91):
    a = noise(N, 0, seed, (80, 2))
    return stuff((0.42, 0.30, 0.19), relief((a, 0.15)), a * 0.07)


def steel(seed=95):
    a = noise(N, 4, seed)
    return stuff((0.42, 0.42, 0.43), relief((a, 0.08)), a * 0.04)


def hide(seed=101):
    """suede pieced together: worn pale on its creases, seams with stitches along them"""
    f = creases(seed, 34, 22, 1.4)
    f = (f - f.mean()) / f.std()
    b = noise(N, 46, seed + 2)
    m = noise(N, 9, seed + 3)
    t = noise(N, 1.2, seed + 4)
    y, x = np.mgrid[0:N, 0:N].astype(float)
    wob = noise(N, 60, seed + 6) * 5
    sv = np.minimum(abs((x + wob - 250) % N - N / 2), abs((x + wob - 760) % N - N / 2))
    sh = abs((y + noise(N, 60, seed + 7) * 5 - 430) % N - N / 2)
    d = np.minimum(sv, np.where((x + wob - 250) % N > N / 2, sh, 1e3))
    seam = np.exp(-((d / 3.2) ** 2))
    lip = np.exp(-(((d - 9) / 5) ** 2))
    along = np.where(sv < sh, y, x)
    st = np.exp(-(((d - 10) / 2.2) ** 2)) * (np.sin(along * 2 * np.pi / 24) > 0.1)
    return stuff(
        (0.52, 0.455, 0.375),
        relief((f, 0.24), (m, 0.10), (t, 0.08), (lip - 1.6 * seam + 0.5 * st, 0.16)),
        np.clip(f, -1.5, 1.6) * 0.045 + b * 0.075 + m * 0.045 + t * 0.03 - 0.45 * seam + 0.10 * lip + 0.28 * st,
    )


def quilt(seed=111):
    """dark leather sewn in rows"""
    a = leather(seed)
    y, x = np.mgrid[0:N, 0:N].astype(float)
    k = 128
    wx = noise(N, 40, seed + 3) * 7
    wy = noise(N, 34, seed + 4) * 7
    p1 = (x + wx + (y + wy) * 0.5) % k
    p2 = (x + wx - (y + wy) * 0.5) % k
    u = np.sin(np.pi * p1 / k) ** 0.35
    v = np.sin(np.pi * p2 / k) ** 0.35
    h = u * v * (0.75 + 0.25 * np.clip(noise(N, 70, seed + 5), -1, 1))
    knot = 0 * h
    f = creases(seed + 9, 30, 24)
    b = noise(N, 20, seed)
    return stuff(
        (0.25, 0.175, 0.12),
        relief((h, 0.30), (f, 0.10), (noise(N, 3, seed), 0.08)),
        (h - 0.6) * 0.16 + b * 0.09 + noise(N, 60, seed + 6) * 0.10 + np.clip(f, -1.5, 1.5) * 0.05,
    )


KINDS = dict(
    wool=wool,
    linen=linen,
    homespun=homespun,
    leather=leather,
    fur=fur,
    tuft=fur,
    felt=felt,
    hair=hair,
    straw=straw,
    bead=bead,
    bronze=bronze,
    wood=wood,
    steel=steel,
    hide=hide,
    quilt=quilt,
)
CARDS = 8


def cards(w, h, seed=5, strands=78, tint=None, curl=False):
    """a row of CARDS tufts, roots at the bottom: fur, and in the second half long hair without a colour. colour, normal, cover"""
    from PIL import Image, ImageDraw

    k = 4
    g = np.random.default_rng(seed)
    cw = w // CARDS
    tone = Image.new("F", (w * k, h * k), 0.62)
    cov = Image.new("L", (w * k, h * k), 0)
    hi = Image.new("F", (w * k, h * k), 0)
    A, B, C = ImageDraw.Draw(tone), ImageDraw.Draw(cov), ImageDraw.Draw(hi)
    W = cw * k
    H = h * k
    for c in range(CARDS):
        tilt = g.normal(0, 0.05)
        tone_ = g.uniform(0.90, 1.08)
        clump = g.uniform(0.2, 0.8, 4)
        for i in range(strands + 26):
            under = i < 26
            x0 = g.uniform(0.10, 0.90)
            L = g.uniform(0.30, 0.55) if under else g.uniform(0.55, 0.99)
            to = clump[g.integers(4)]
            x1 = x0 + (to - x0) * g.uniform(0.1, 0.6) * L + tilt * L + g.normal(0, 0.035)
            long = c >= CARDS // 2
            bend = g.normal(0, 0.05)
            t = np.linspace(0, 1, 14)
            L = min(0.99, L * 1.25 + 0.1) if long else L
            wv = 0 * t if long or not curl else 0.035 * np.sin(t * 9 + x0 * 40 + g.uniform(0, 2))
            x = np.clip(x0 + (x1 - x0) * t**1.4 + bend * np.sin(t * np.pi * (2 if long else 1)) + wv, 0.03, 0.97)
            y = t * L
            q = (1 - t**1.7) * g.uniform(0.009, 0.021) * (1.7 if under else 1) + 0.0035
            q = q * (1.35 if curl and not long else 1)
            shade = tone_ * (0.80 + 0.24 * t) * g.uniform(0.74, 1.22) * (0.8 if under else 1)
            y0 = 0 if long else g.uniform(0, 0.16)
            P = lambda x, y, y0=y0: (c * W + x * W, H - min(1, y0 + y * (1 - y0)) * H)
            for a in range(13):
                poly = [P(x[a] - q[a], y[a]), P(x[a + 1] - q[a + 1], y[a + 1]), P(x[a + 1] + q[a + 1], y[a + 1]), P(x[a] + q[a], y[a])]
                A.polygon(poly, fill=float(shade[a]))
                B.polygon(poly, fill=255)
                C.polygon([P(x[a] - q[a], y[a]), P(x[a + 1] - q[a + 1], y[a + 1]), P(x[a + 1], y[a + 1]), P(x[a], y[a])], fill=-1.0)
                C.polygon([P(x[a], y[a]), P(x[a + 1], y[a + 1]), P(x[a + 1] + q[a + 1], y[a + 1]), P(x[a] + q[a], y[a])], fill=1.0)
    f = lambda im: np.asarray(im, np.float32).reshape(h, k, w, k).mean((1, 3))
    cv = f(cov) / 255
    v = np.linspace(1, 0, h)[:, None]
    on = np.maximum(cv, 1e-3)
    m = np.asarray(cov, np.float32) / 255
    t = (np.asarray(tone, np.float32) * m).reshape(h, k, w, k).mean((1, 3)) / on
    t = np.where(cv > 0.02, t, 0.55 + 0.5 * v)
    half_ = (np.arange(w) >= w // 2)[None, :, None]
    col = np.clip(np.where(half_, np.array((0.60, 0.58, 0.56)), np.array(tint or (0.50, 0.395, 0.295))) * t[..., None], 0, 1)
    s = f(hi) * 0.45
    n = np.dstack([s, 0 * s, np.ones_like(s)])
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    o = np.ones((h, w, 1))
    return np.dstack([col, o]).astype(np.float32), np.dstack([n * 0.5 + 0.5, o]).astype(np.float32), cv
