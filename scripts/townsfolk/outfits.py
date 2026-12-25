from men import *


# ---------------------------------------------------------------- layers both can wear
def trans(m):
    return {"C": m.C, "man": isinstance(m, Man)}


def cape(m, w, hem=1.20, kind="wool", loose=0.010, neck=None, fold=0.016, seed=3, flare=0.03, cols=72, rows=(8, 9, 8), arm=0.72, ease=0.012):
    """over the shoulders, arms and all"""
    neck = neck or (
        ((0, 56), (40, 60), (90, 66), (140, 64), (180, 63)) if isinstance(m, Man) else ((0, 60), (30, 63), (90, 72), (140, 66), (180, 64))
    )
    u = Under(w.outer)
    th = np.linspace(-np.pi, np.pi, cols, endpoint=False)
    p = robe(
        u,
        m.rig,
        m.C,
        th,
        lambda t: curve(t, neck),
        None,
        hem,
        kind,
        loose=loose,
        flare=flare,
        fold=fold,
        seed=seed,
        ks=(6, 9, 14),
        rows=rows,
        taut_dome=True,
        low_ease=ease,
    )
    W = u.weights(p.V)
    q = p.copy()
    q.W = W.copy()
    only(q, m.rig)
    p.W = W * arm + q.W * (1 - arm)
    return p


def cloak(m, w, a=58, b=302, hem=0.30, kind="wool", fold=0.055, flare=0.05, seed=4, cols=64, loose=0.016, rows=(8, 9, 18), neck=None, front=None):
    """from the shoulders down the back; it covers the angles a to b, counted from the front over the left side"""
    neck = neck or (
        ((0, 54), (40, 58), (90, 64), (140, 62), (180, 61)) if isinstance(m, Man) else ((0, 58), (30, 62), (90, 70), (140, 64), (180, 62))
    )
    u = Under(w.outer)
    th = np.radians(np.linspace(a, b, cols))
    t = np.mod(th + np.pi, 2 * np.pi) - np.pi
    f = lambda x: curve(np.mod(x + np.pi, 2 * np.pi) - np.pi, neck)
    p = robe(
        u,
        m.rig,
        m.C,
        t,
        f,
        None,
        hem,
        kind,
        closed=False,
        loose=loose,
        flare=flare,
        fold=fold,
        seed=seed,
        ks=(5, 8, 12, 17),
        rows=rows,
        taut_dome=True,
        low_ease=0.018,
        hem_of=(lambda t: front * np.clip(np.cos(t), 0, 1)) if front else None,
    )
    p.X = p.V.reshape(-1, cols, 3).copy()
    q = cloak_weights(p, m.rig, u, 1.02)
    q.X = p.X
    return q


def edge(p, which):
    X = p.X
    return {"neck": X[0], "hem": X[-1], "left": X[:, 0], "right": X[:, -1]}[which]


def fur_over(p, m, length=0.055, width=0.022, seed=1, share=1.0, lift=0.40, part=None, thick=0.010):
    """the sheet and tufts all over it"""
    q = p if part is None else p.keep(part(p.centres()))
    base = p.copy()
    base.V = base.V
    return join(base, locks(q, m.rig, 0, length, width, lift, seed, share=share))


def fur_hat(m, brow=((0, 22), (50, 17), (80, -2), (110, -22), (180, -30)), crown="wool", seed=2, tall=0.03):
    """a woollen crown and a broad band of fur"""
    c = m.hat(crown, ((0, 20), (60, 16), (90, 4), (140, -10), (180, -14)), lambda f, t: 0.014 + tall * (1 - f) ** 2)
    b = cap(
        m.scalp,
        m.rig,
        m.H,
        lambda t: curve(t, brow),
        "fur",
        ease=lambda f, t: 0.012 + 0.022 * np.sin(np.clip((f - 0.70) / 0.30, 0, 1) * np.pi) ** 0.6 * (f > 0.70),
        rows=16,
    )
    z = np.repeat(np.arange(15), 48 * 2)
    band = b.keep(z >= 10)
    band.W[:] = 0
    band.W[:, m.rig.col["head"]] = 1
    return c, join(band, locks(band, m.rig, 0, 0.030, 0.012, 0.45, seed, share=1.3))


def hood(m, w, kind="wool", on=None, seed=5, front=52, fall=1.33, gap=0.018):
    """drawn up over the head, a cape on the shoulders"""
    ch = w.head.centres()
    u = Under(w.head.keep(ch[:, 2] > m.H[2] - 0.16), m.skin.keep(m.skin.centres()[:, 2] > m.H[2] - 0.13))
    th = np.radians(np.linspace(front, 360 - front, 48))
    X = robe_down(u, Under(w.outer), m.H, th, fall, gap, 0.004, seed)
    p = over(grid(X, False, metric(X, False, TILE), m.rig, PIC[kind]), [w.outer], m.H[2] - 0.17, 0.013)
    k = m.rig.col
    z = p.V[:, 2] - m.H[2]
    t = smoothstep(-0.10, -0.20, z)[:, None]
    b = np.zeros_like(p.W)
    b[:, k["head"]] = 1
    c = np.zeros_like(p.W)
    c[:, k["upper_chest"]] = 1
    p.W = b * (1 - t) + c * t
    return lined(p, 0.004)


def hood_down(m, w, kind="wool", seed=6):
    """thrown back: a thick roll about the neck, a point behind"""
    a = np.linspace(0, 2 * np.pi, 30, endpoint=False)
    z = m.C[2] + (0.205 if isinstance(m, Man) else 0.175)
    r = 0.092 if isinstance(m, Man) else 0.080
    y = 0.030
    g = np.random.default_rng(seed)
    P = np.stack([r * 1.08 * np.sin(a), y - r * np.cos(a), z + 0.028 * (1 - np.cos(a)) / 2 - 0.045 * np.clip(np.cos(a), 0, 1) ** 2], 1)
    rad = 0.020 + 0.016 * (1 - np.cos(a)) / 2 + 0.003 * np.sin(5 * a)
    p = rope(np.r_[P, P[:1]], np.r_[rad, rad[:1]], m.rig, kind, 8, cap_ends=False)
    W = np.zeros_like(p.W)
    W[:, m.rig.col["upper_chest"]] = 0.75
    W[:, m.rig.col["neck"]] = 0.25
    p.W = W
    return p


def pouch(m, w, x=-0.10, z=0.965, size=(0.075, 0.04, 0.085), kind="leather"):
    u = Under(w.outer)
    d = np.array([x, -0.13, 0])
    d /= np.linalg.norm(d)
    c = np.array([0, m.C[1], z - 0.03])
    r = u.out(c, d)
    return weigh(box(c + d * (r + size[1] * 0.45), size, m.rig, kind, np.array([[-d[1], d[0], 0], [-d[0], -d[1], 0], [0, 0, 1.0]]).T), u)


def knife(m, w, x=0.12, z=0.94):
    u = Under(w.outer)
    d = np.array([x, -0.10, 0])
    d /= np.linalg.norm(d)
    c = np.array([0, m.C[1], z])
    r = u.out(c, d)
    at0 = c + d * (r + 0.016)
    T = np.array([[-d[1], d[0], 0], [-d[0], -d[1], 0], [0, 0, 1.0]]).T
    a = box(at0 + np.array([0, 0, -0.055]), (0.030, 0.018, 0.15), m.rig, "leather", T)
    b = box(at0 + np.array([0, 0, 0.05]), (0.022, 0.018, 0.085), m.rig, "wood", T)
    return weigh(join(a, b), u)


def brooch(m, p, deg, elev, rad=0.028, kind="bronze", oval=1.0, u=None):
    u = u or Under(p)
    t, e = math.radians(deg), math.radians(elev)
    d = np.array([math.sin(t) * math.cos(e), -math.cos(t) * math.cos(e), math.sin(e)])
    r = u.out(m.C, d)
    at0 = m.C + d * r
    _, n, _, _ = u.tree.find_nearest(Vector(at0))
    n = np.array(n)
    n = n if n @ d > 0 else -n
    return weigh(disc(at0 - n * 0.003, n, rad, 0.014, m.rig, kind, 12, oval), u), at0 + n * 0.012


def trim(m, path, u, length=0.040, width=0.014, rad=0.012, seed=0, closed=False, share=1.2):
    return roll(path, m.rig, rad, length, width, seed, u, closed, share=share, lift=0.6)


def apron_bib(m, w, kind="leather", hem=0.42, wide=50, top=1.30):
    """leather over chest and thighs, held by a strap round the neck"""
    u = Under(w.outer)
    zs = np.r_[np.linspace(top, 1.0, 8), np.linspace(0.95, hem, 9)]
    n = 22
    X = []
    ang = np.array([np.radians(np.linspace(-1, 1, n) * np.interp(z, [hem, 0.98, 1.06, top], [wide, wide, 34, 24])) for z in zs])
    full = tube(u, m.rig, lambda z: m.C[:2], zs, FULL, 0.014, hang_from=1.0)
    R = np.linalg.norm(full[..., :2] - m.C[:2], axis=2)
    X = np.array([np.stack([at(t, r) * np.sin(t), m.C[1] - at(t, r) * np.cos(t), np.full(n, z)], 1) for t, r, z in zip(ang, R, zs)])
    for _ in range(2):
        Y = X.copy()
        Y[1:-1] = (X[:-2] + 2 * X[1:-1] + X[2:]) / 4
        X = Y
    p = lined(weigh(over(grid(X, False, metric(X, False, TILE), m.rig, PIC[kind]), [w.outer], 9, 0.010), u), 0.004)
    out = [p]
    for s in (0, -1):
        a = X[0, s]
        sg = np.sign(a[0])
        q = np.array(
            [
                a,
                [sg * 0.085, -0.09, 1.40],
                [sg * 0.092, -0.01, 1.455],
                [sg * 0.080, 0.08, 1.43],
                [sg * 0.02, 0.14, 1.30],
                [-sg * 0.05, 0.16, 1.16],
                [-sg * 0.10, 0.12, 1.03],
            ]
        )
        q, _ = along(q, 26)
        C = np.array([0, m.C[1], m.C[2] - 0.02])
        d = q - C
        d /= np.linalg.norm(d, axis=1, keepdims=True)
        q = np.array([C + e * (u.out(C, e, 0.8) + 0.007) for e in d])
        out.append(weigh(rope(q, 0.009, m.rig, kind, 4), u))
    return join(*out)


def strap(m, u, a, b, rad=0.010, kind="wool", n=18, lift=0.008):
    x = np.sign(a[0])
    P, _ = along(np.array([a, [x * 0.082, -0.10, 1.36], [x * 0.090, -0.02, 1.42], [x * 0.088, 0.06, 1.40], b]), n)
    C = np.array([0, m.C[1], m.C[2] - 0.02])
    for i in range(n):
        d = P[i] - C
        d /= np.linalg.norm(d)
        r = u.out(C, d, 0.8)
        P[i] = C + d * (r + lift)
    return weigh(rope(P, rad, m.rig, kind, 5), u)


def gown_over(w0, W, kind="wool", top=1.262, hem=0.20, seed=7, fold=0.05, flare=0.07, cols=72):
    """the strapped dress of the north: a tube from the armpits down, held by two straps"""
    th = np.linspace(-np.pi, np.pi, cols, endpoint=False)
    u = Under(W.t)
    zs = np.r_[np.linspace(top, 1.02, 9), np.linspace(0.96, hem, 16)]
    X = tube(u, w0.rig, lambda z: w0.C[:2], zs, th, 0.010, hang_from=1.02, flare=flare, fold=fold, seed=seed, ks=(6, 9, 13))
    X[0:2, :, 2] += 0.012 * np.cos(th) * (np.cos(th) > 0)
    for _ in range(2):
        Y = X.copy()
        Y[1:-1] = (X[:-2] + 2 * X[1:-1] + X[2:]) / 4
        X = Y
    top_in = X[:1].copy()
    top_in[..., :2] = w0.C[:2] + (top_in[..., :2] - w0.C[:2]) * 0.93
    X = np.concatenate([top_in, X])
    p = grid(X, True, metric(X, True, TILE), w0.rig, PIC[kind])
    a = skirt_weights(p, w0.rig, 0.45, 0.98).W.copy()
    b = u.weights(p.V)
    t = smoothstep(0.90, 1.02, p.V[:, 2])[:, None]
    p.W = a * (1 - t) + b * t
    return p


def wrapped_legs(m, low="homespun", high="wool", baggy=1.16):
    """wide breeches to the knee, strips of cloth wound round the shins"""
    up = []
    dn = []
    for x in "lr":
        up.append(m.leg(x, high, rad=((0, 0.088), (0.30, 0.080 * baggy), (0.46, 0.078 * baggy), (0.54, 0.060), (0.56, 0.050)), end=0.0, rows=14))
        h, kn, f = (m.J[b + x] for b in ("upper_leg_", "lower_leg_", "foot_"))
        T = up[-1]
        cut = T.centres()[:, 2] > kn[2] - 0.075
        up[-1] = T.keep(cut)
        dn.append(
            limb(
                [kn + (f - kn) * 0.03, f + (f - kn) * 0.03],
                ((0, 0.060), (0.25, 0.064), (0.7, 0.052), (1, 0.048)),
                m.rig,
                [(0, {"lower_leg_" + x: 1}), (1, {"lower_leg_" + x: 1})],
                low,
                rows=34,
                cols=14,
                crease=0.015,
                bands=9,
                band=0.011,
                seed=3,
            )
        )
    return join(*up), join(*dn)


def long_beard(h, to, by=1.9, narrow=0.82):
    """draws the beard out"""
    p = h.part
    d = p.V - to
    k = smoothstep(-0.045, -0.080, d[:, 2]) * smoothstep(-0.050, -0.078, d[:, 1])
    p.V[:, 2] += (d[:, 2] + 0.045) * (by - 1) * 1.5 * k * (d[:, 2] < -0.045)
    p.V[:, 0] *= 1 - (1 - narrow) * k
    p.N = smooth_normals(p)


class Dressed(Worn):
    pass


def her(w, k=None, dye=1, kind="wool", arms=None, shoes=True, **o):
    q = Worn(w)
    q.t = q.on(k if k is not None else w.kirtle(kind, **o), dye, True)
    q.on(w.arms(kind), arms or dye, True)
    q.on(w.hands)
    q.on(w.shoes)
    q.head = q.on(w.head)
    return q
