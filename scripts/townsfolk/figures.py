from north import *


def kerchief(m, w, kind="linen", low=0, seed=2, tail=True, front=26):
    """tied at the nape"""
    c = m.coif(
        kind,
        ((0, front), (35, front - 7), (70, 2), (95, -16), (130, -40), (180, -50)),
        ease=lambda f, t: 0.009 + 0.003 * np.sin(t * 4 + f * 5) * f,
        snug=True,
    )
    if not tail:
        return c
    n = np.array([0, m.H[1] + 0.092, m.H[2] - 0.085])
    T = []
    for x in (-1, 1):
        P, _ = along(np.array([n, n + [x * 0.022, 0.022, -0.02], n + [x * 0.040, 0.028, -0.075], n + [x * 0.046, 0.022, -0.125]]), 8)
        T.append(rope(P, np.array([0.010, 0.013, 0.016, 0.019, 0.021, 0.022, 0.020, 0.006]), m.rig, kind, 5, (1, 0, 0)))
        T[-1].V[:, 1] = n[1] + 0.0 + (T[-1].V[:, 1] - n[1]) * 0.75
    kn = disc(n - np.array([0, 0.01, 0]), (0, 1, 0), 0.017, 0.022, m.rig, kind, 8)
    q = join(*T, kn)
    q.W[:, m.rig.col["neck"]] = 0.5
    q.W[:, m.rig.col["head"]] = 0.5
    return join(c, q)


def wimple(m, w, kind="linen"):
    """under the chin and over the neck"""
    u = Under(m.skin.keep(m.skin.centres()[:, 2] > 1.36))
    th = np.linspace(-np.pi, np.pi, 36, endpoint=False)
    X = []
    for z, e in ((1.545, 0.004), (1.52, 0.006), (1.49, 0.008), (1.46, 0.012), (1.43, 0.022), (1.405, 0.040), (1.385, 0.060)):
        r = fill(np.array([u.out(np.array([0, m.H[1] - 0.005, z]), (math.sin(t), -math.cos(t), 0), 0.4) for t in FULL]))
        r = taut(np.minimum(r, 0.118), FULL) + e
        q = at(th, r)
        zz = z - 0.078 * smoothstep(75, 0, np.degrees(np.abs(th))) * smoothstep(1.40, 1.545, z)
        X.append(np.stack([q * np.sin(th), m.H[1] - 0.005 - q * np.cos(th), zz], 1))
    X = np.array(X)
    p = grid(X, True, metric(X, True, TILE), m.rig, PIC[kind])
    k = m.rig.col
    t = smoothstep(1.49, 1.41, p.V[:, 2])
    p.W[:] = 0
    p.W[:, k["head"]] = 1 - t
    p.W[:, k["upper_chest"]] = t
    return p


_M = {}


def men(slim):
    if slim not in _M:
        _M[slim] = Man(slim)
        _M[slim].scalp0 = _M[slim].scalp
    return _M[slim]


def head(m, n, **o):
    d = {
        "NordicWarrior": dict(drop=no_cloak),
        "VikingInfantry": dict(drop=no_helmet),
        "RomanStatesman": dict(scale=1.04),
        "VikingSoldierA": dict(drop=no_cowl),
    }.get(n, {})
    m.whose = n
    m.scalp = m.scalp0
    return Head(n, m.rig, m.head_at, **{**d, **o})


def no_cowl(q, c, d):
    return (d[:, 2] < -0.075) & ((c.max(1) < 0.27) & (np.hypot(d[:, 0], d[:, 1]) > 0.085) | (np.hypot(d[:, 0], d[:, 1]) > 0.14))


def under_hat(m, h):
    m.whose = h.name
    m.scalp = skull(m, h)


F = {}


def figure(f):
    F[f.__name__] = f
    return f


# ------------------------------------------------------------------------------- the market town and the castle
@figure
def Farmer():
    m = men(0.80)
    h = head(m, "VillagerMan")
    under_hat(m, h)
    w = basic(m, h, hem=0.62)
    w.on(m.belt(w.t, half=0.017))
    w.on(pouch(m, w))
    w.on(hood_down(m, w), 2)
    w.on(m.hat("straw", ((0, 8), (180, 4)), lambda f, t: 0.012 + 0.13 * smoothstep(0.72, 1, f) + 0.010 * np.sin(3 * t) * f**4, rows=16, cols=40))
    return w, h.pic, {1: (0.62, 0.62, 0.44), 2: (0.62, 0.50, 0.38), 3: (0.9, 0.6, 0.4)}


@figure
def Burgher():
    m = men(0.72)
    h = head(m, "RomanStatesman")
    under_hat(m, h)
    w = basic(m, h, hem=0.34, flare=0.07, fold=0.07)
    w.on(m.belt(w.t, half=0.014))
    w.on(knife(m, w))
    w.on(pouch(m, w))
    w.on(cape(m, w, 1.22), 2)
    w.on(hood_down(m, w), 2)
    w.on(
        m.hat(
            "felt",
            ((0, 24), (50, 20), (90, 8), (140, -8), (180, -12)),
            lambda f, t: 0.012 + 0.030 * np.sin(np.clip(f * 1.15, 0, 1) * np.pi) ** 0.8 + 0.012 * smoothstep(0.86, 0.95, f),
        ),
        1,
    )
    return w, h.pic, {1: (0.50, 0.26, 0.22), 2: (0.42, 0.46, 0.52), 3: (0.9, 0.6, 0.4)}


@figure
def Smith():
    m = men(0.92)
    h = head(m, "VikingSoldierA")
    under_hat(m, h)
    w = basic(m, h, hem=0.62)
    w.on(apron_bib(m, w))
    w.on(m.belt(join(w.t), half=0.018, gap=0.020))
    w.on(m.coif("linen", ((0, 30), (40, 24), (75, -12), (110, -34), (180, -42)), ease=0.006), 0)
    return w, h.pic, {1: (0.78, 0.74, 0.66), 2: (0.40, 0.36, 0.33), 3: (0.9, 0.6, 0.4)}


@figure
def Elder():
    m = men(0.76)
    h = head(m, "NordicWarrior", low=-0.22, drop=lambda q, c, d: no_cloak(q, c, d) | (d[:, 2] < 0.03) & ((abs(d[:, 0]) > 0.092) | (d[:, 1] > 0.03)))
    long_beard(h, m.head_at, 1.7)
    w = basic(m, h, hem=0.40, flare=0.07, fold=0.06)
    w.on(m.belt(w.t, half=0.014))
    w.on(hood(m, w), 2)
    return w, h.pic, {1: (0.44, 0.40, 0.36), 2: (0.55, 0.42, 0.30), 3: (1.02, 1.01, 0.99)}


@figure
def Goodwife():
    m = Woman("mother")
    w = her(m)
    w.on(m.belt(w.t))
    w.on(m.apron(w.t), 2)
    c = w.on(m.coif(snug=True), 2)
    m.wear = [w.outer]
    w.on(m.veil(on=c), 2)
    return w, m.pic, {1: (0.62, 0.30, 0.24), 2: (0.95, 0.91, 0.82), 3: (0.75, 0.5, 0.3)}


@figure
def Maid():
    m = Woman("girl")
    w = her(m, seed=4)
    w.on(m.belt(w.t))
    combed(m, w)
    w.on(m.bun(), 3)
    u = Under(w.outer)
    path = np.array(
        [
            [0.0, 0.085, 1.56],
            [0.055, 0.095, 1.47],
            [0.10, 0.03, 1.415],
            [0.105, -0.08, 1.36],
            [0.09, -0.14, 1.27],
            [0.085, -0.165, 1.17],
            [0.082, -0.165, 1.06],
        ]
    )
    path[2:] = u.clear(path[2:], 0.022)
    w.on(weigh(braid(path, m.rig), u), 3)
    w.on(m.apron(w.t, 34, hem=0.40), 2)
    return w, m.pic, {1: (0.40, 0.52, 0.62), 2: (0.92, 0.89, 0.81), 3: (0.95, 0.72, 0.42)}


@figure
def Widow():
    m = Woman("grandmother")
    w = her(m, seed=9)
    w.on(m.belt(w.t))
    w.on(wimple(m, w), 2)
    c = w.on(m.coif(snug=True), 2)
    c2 = cloak(m, w, 52, 308, 0.16)
    w.on(lined(c2, 0.006), 1, True)
    m.wear = [w.outer]
    w.on(m.veil(on=c), 2)
    return w, m.pic, {1: (0.34, 0.32, 0.34), 2: (0.90, 0.88, 0.83), 3: (1.0, 0.99, 0.98)}


@figure
def Marketer():
    m = Woman("narrow")
    w = her(m, seed=12)
    w.on(m.belt(w.t))
    w.on(m.apron(w.t, 60, hem=0.30, seed=8), 2)
    w.on(kerchief(m, w), 2)
    w.on(cape(m, w, 1.10, seed=8, fold=0.02), 2)
    return w, m.pic, {1: (0.66, 0.52, 0.26), 2: (0.80, 0.56, 0.46), 3: (0.5, 0.35, 0.25)}


# ------------------------------------------------------------------------------- the north
WOLF = (0.40, 0.36, 0.32)
BEAR = (0.25, 0.185, 0.14)
SHEEP = (0.72, 0.66, 0.55)
DEER = (0.44, 0.31, 0.21)


def lass(face, seed, hem=0.64, kind="wool", wraps=False, **o):
    """a tunic to the middle of the thighs, trousers, tall boots"""
    m = Woman(face)
    w = Worn(m)
    w.t = w.on(m.kirtle(kind, hem=hem, flare=0.018, fold=0.05, seed=seed, rows=(9, 9, 10), cols=68, **o), 1, True)
    w.sleeves = w.on(m.arms(kind), 1, True)
    w.on(join(m.leg("l"), m.leg("r")), 2)
    w.on(her_boots(m, wraps="homespun" if wraps else None))
    w.on(m.hands)
    w.head = w.on(m.head)
    return m, w


def lad(name, slim, hem=0.62, wraps=True, **o):
    m = men(slim)
    h = head(m, name, **o)
    c = h.part.centres()
    r = np.hypot(c[:, 0], c[:, 1] - 0.03)
    h.part = h.part.keep(~((c[:, 2] < 1.505) & (r > 0.066) & (r < 0.100)))
    under_hat(m, h)
    w = basic(m, h, hem=hem, flare=0.018, fold=0.05, neck="wool", wraps=wrapped_legs(m) if wraps else None)
    w.sleeves = w.all[1]
    if not wraps:
        w.on(boots(m, wide=1.03))
    return m, h, w


def on_top(w, p, dye=0):
    w.on(p, dye)
    w.over = p if w.over is None else join(w.over, p)
    w.outer = join(w.outer, p)
    return p


def in_coat(m, w, dye=2, hem=0.52, gape=15, seed=41, **o):
    w.all = [p for p in w.all if p is not w.sleeves]
    c = coat(m, w, hem=hem, gape=gape, seed=seed)
    X = c.X
    s = coat_sleeves(m)
    w.on(s, dye)
    k = lined(c, 0.005)
    w.on(k, dye)
    w.outer = join(w.outer, c, s)
    w.on(fleeced(m, w, c, s, **o))
    c.X = X
    return c


@figure
def Herder():
    m, h, w = lad("VikingSoldierA", 0.84)
    w.fur = WOLF
    j = on_top(w, jerkin(m, w, "hide"))
    w.on(broad(m, j))
    w.on(knife(m, w))
    w.on(pouch(m, w))
    w.on(bracers(m, w.sleeves))
    [w.on(p, d) for p, d in zip(fur_hat(m), (2, 0))]
    c = cloak(m, w, -38, 232, 0.46, front=0.10)
    w.on(lined(c, 0.006), 2)
    b, _ = brooch(m, c, -37, 30, 0.030)
    w.on(b)
    k = cape(m, w, 1.29, "fur", loose=0.022, cols=44, rows=(7, 8, 5))
    w.on(fur_over(k, m, 0.060, 0.017, 3, 0.8))
    return w, h.pic, {1: (0.34, 0.33, 0.31), 2: (0.30, 0.27, 0.25), 3: (0.80, 0.62, 0.42)}


@figure
def Fisher():
    m, h, w = lad("Bandit", 0.82, wraps=False, drop=lambda q, c, d: (d[:, 2] < -0.07) & (np.hypot(d[:, 0], d[:, 1]) > 0.10))
    w.fur = SHEEP
    w.curl = True
    j = on_top(w, jerkin(m, w, "quilt", hem=0.74))
    w.on(lacing(m, j))
    w.on(broad(m, j))
    w.on(knife(m, w))
    w.on(bracers(m, w.sleeves))
    w.on(trim(m, j.X[0], Under(j), 0.034, 0.012, 0.020, 5, True))
    c = w.on(
        m.coif(
            "leather",
            ((0, 17), (45, 12), (70, -6), (92, -30), (112, -34), (140, -30), (180, -34)),
            ease=lambda f, t: 0.009 + 0.003 * np.sin(6 * t) * f,
        )
    )
    P = np.concatenate([c.X[:, 24], c.X[:, 0][::-1]])
    for q in (
        rope(along(np.concatenate([c.X[::-1, 24], c.X[1:, 0]]), 20)[0], 0.0045, m.rig, "leather", 4),
        rope(np.r_[c.X[-1], c.X[-1][:1]], 0.0055, m.rig, "leather", 4, cap_ends=False),
    ):
        q.W[:] = 0
        q.W[:, m.rig.col["head"]] = 1
        w.on(q)
    return w, h.pic, {1: (0.52, 0.36, 0.17), 2: (0.27, 0.25, 0.24), 3: (0.6, 0.45, 0.3)}


@figure
def Greybeard():
    m, h, w = lad("NordicWarrior", 0.80, hem=0.50, low=-0.22)
    long_beard(h, m.head_at, 2.1)
    w.fur = BEAR
    w.on(broad(m, w.t, studs=False))
    w.on(pouch(m, w))
    w.on(bracers(m, w.sleeves))
    c = cloak(m, w, 48, 312, 0.26)
    w.on(lined(c, 0.006), 2)
    k = cape(m, w, 1.25, "fur", loose=0.026, cols=48, rows=(7, 9, 6))
    w.on(fur_over(k, m, 0.066, 0.018, 3, 0.85))
    return w, h.pic, {1: (0.36, 0.30, 0.25), 2: (0.21, 0.22, 0.24), 3: (1.12, 1.10, 1.06)}


@figure
def Hunter():
    m, h, w = lad("NordicWarrior", 0.90, wraps=False, low=-0.20, drop=lambda q, c, d: no_cloak(q, c, d))
    w.fur = SHEEP
    w.curl = True
    w.on(broad(m, w.t))
    c = in_coat(m, w, 2, hem=0.56, gape=24)
    w.on(knife(m, w))
    return w, h.pic, {1: (0.20, 0.19, 0.19), 2: (0.86, 0.78, 0.70), 3: (0.66, 0.46, 0.28)}


@figure
def Weaver():
    m, w = lass("heart", 14, kind="homespun")
    j = on_top(w, jerkin(m, w, "leather", hem=0.80))
    w.on(lacing(m, j, 1.28))
    w.on(broad(m, j))
    w.on(knife(m, w))
    w.on(bracers(m, w.sleeves))
    combed(m, w)
    for x in (1, -1):
        w.on(skull_braid(m, 30 * x, 18, 172 * x, 6, 12), 3)
    w.on(tresses(m, w, 50, 0.40, 3), 3)
    return w, m.pic, {1: (0.96, 0.94, 0.90), 2: (0.27, 0.24, 0.22), 3: (1.0, 0.80, 0.52)}


@figure
def Housewife():
    m, w = lass("broad", 15, wraps=True)
    w.fur = SHEEP
    w.curl = True
    w.on(broad(m, w.t, studs=False))
    in_coat(m, w, 2, hem=0.60, gape=20, seed=43)
    combed(m, w)
    w.on(m.bun((0, 0.085, 1.690), 0.040), 3)
    for x in (1, -1):
        w.on(skull_braid(m, 34 * x, 14, 165 * x, 34, 8), 3)
    return w, m.pic, {1: (0.44, 0.22, 0.17), 2: (0.84, 0.80, 0.76), 3: (0.72, 0.50, 0.32)}


@figure
def Seafarer():
    m, w = lass("weathered", 19)
    w.fur = WOLF
    j = on_top(w, jerkin(m, w, "quilt", hem=0.78))
    w.on(broad(m, j))
    w.on(bracers(m, w.sleeves))
    w.on(pouch(m, w))
    combed(m, w)
    w.on(tresses(m, w, 34, 0.24, 9, a=(100, 260)), 3)
    k = cape(m, w, 1.22, "fur", loose=0.016, cols=44, rows=(7, 8, 5))
    b, _ = brooch(m, k, 0, 28, 0.026)
    b.V[:, 1] -= 0.02
    w.on(b)
    w.on(fur_over(k, m, 0.058, 0.017, 8, 0.8))
    u = Under(k)
    path = np.array([[0.03, 0.085, 1.60], [0.075, 0.07, 1.48], [0.11, 0.0, 1.42], [0.10, -0.10, 1.35], [0.088, -0.16, 1.25], [0.082, -0.175, 1.14]])
    path[1:] = u.clear(path[1:], 0.030)
    w.on(weigh(braid(path, m.rig, 0.015), u), 3)
    return w, m.pic, {1: (0.24, 0.30, 0.36), 2: (0.24, 0.21, 0.19), 3: (0.94, 0.88, 0.78)}
