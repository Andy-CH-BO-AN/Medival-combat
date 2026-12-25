from garb import *
import visage


def tinted(p, pc, dyes, skin=(1, 1, 1)):
    """for a look at it: the pictures times the dyes. dyes: channel -> colour"""
    q = p.copy()
    out = list(pc)
    n = len(out)
    m = {}
    for i in np.unique(q.P * 10 + q.D):
        a, d = divmod(i, 10)
        if d in dyes:
            c = np.array([*dyes[d], 1], np.float32)
            x = pc[a]
            b = x[0] if isinstance(x, list) else x
            b = np.clip(b * c, 0, 1)
            b[..., 3] = (x[0] if isinstance(x, list) else x)[..., 3]
            out.append([b, x[1]] if isinstance(x, list) else b)
            m[i] = len(out) - 1
        else:
            m[i] = a
    q.P = np.array([m[a * 10 + d] for a, d in zip(q.P, q.D)])
    return q, out


def bump_field(V, places):
    """moves points: places = [(where, how, how far it reaches)]"""
    X = V.copy()
    for c, d, r in places:
        X += np.asarray(d, float) * np.exp(-((V - np.asarray(c, float)) ** 2).sum(1) / (2 * r * r))[:, None]
    return X


class Woman:
    def __init__(s, face=None):
        s.rig, p = load("VillagerWoman")
        s.pic = picture("VillagerWoman")
        s.bare = s.pic
        c = p.UV.mean(1) % 1
        u, v = c[:, 0], c[:, 1]
        q = p.centres()
        z = q[:, 2]
        ax = abs(q[:, 0])
        M = s.M = at_ease(s.rig)
        lash = (u > 0.248) & (u < 0.306) & (v > 0.645) & (v < 0.705)
        skin = (u < 0.5) & (v > 0.5) & ~lash
        k = lambda m: posed(p.keep(m), M)
        s.skin = k(skin & (z > 1.2) & (ax < 0.3))
        s.hands = k(skin & (ax > 0.5))
        s.hair = k((u > 0.5) & (u < 0.75) & (v < 0.5))
        s.shoes = k((u > 0.75) & (v < 0.5))
        wool = (u < 0.5) & (v < 0.5)
        s.sleeves = [k(wool & (z > 1) & (np.sign(q[:, 0]) == i)) for i in (1, -1)]
        shirt = k((u > 0.5) & (v > 0.5) & (z > 0.93))
        # the breast pockets go: they lie on the shirt as pieces of their own colour
        cu = shirt.UV.mean(1)
        col = colours(shirt, s.pic)[:, :3]
        flap = (cu[:, 1] > 0.915) & (cu[:, 0] > 0.755) & (cu[:, 0] < 0.93)
        shirt = shirt.keep(~flap)
        thighs = k((skin & (z < 1.0) & (z > 0.70) & (ax < 0.3)))
        c = s.skin.centres()
        s.torso = s.skin.keep(c[:, 2] < 1.40)
        s.under = Under(join(shirt, s.torso.keep(s.torso.centres()[:, 2] < 1.392)))
        s.low = Under(join(shirt, thighs))
        if face:
            s.skin.V = visage.move(s.skin.V, visage.FACES[face])
            s.skin.N = smooth_normals(s.skin)
            s.pic = visage.skin(s.pic, **visage.SKINS[face])
        c = s.skin.centres()
        s.head = s.skin.keep((c[:, 2] > 1.395) | (abs(c[:, 0]) < 0.105) & (c[:, 2] > 1.29))
        s.scalp = Under(s.skin.keep(s.skin.centres()[:, 2] > 1.46))
        s.C = np.array([0, 0.012, 1.26])
        s.H = np.array([0, 0.02, 1.60])

    def kirtle(s, kind="wool", neck=((0, 54), (30, 60), (90, 71), (140, 64), (180, 62)), hem=0.045, cols=80, **o):
        o = {**dict(flare=0.10, fold=0.075, ks=(7, 10, 15, 21), seed=1), **o}
        th = np.linspace(-np.pi, np.pi, cols, endpoint=False)
        p = robe(s.under, s.rig, s.C, th, lambda t: curve(t, neck), 1.0, hem, kind, u_low=s.low, **o)
        a = skirt_weights(p, s.rig, 0.45, 0.98).W.copy()
        b = s.under.weights(p.V)
        t = smoothstep(0.90, 1.02, p.V[:, 2])[:, None]
        p.W = a * (1 - t) + b * t
        return p

    def arms(s, kind="wool", cut=0.0, puff=0.0):
        out = []
        for q, x in zip(s.sleeves, (1, -1)):
            q = recut(q, kind, (x * 0.22, 0, -1))
            if puff:
                q.V += puff * vertex_normals(q)
            out.append(q)
        return join(*out)

    def belt(s, on, z=1.0, half=0.016, gap=0.004, kind="leather", cols=40, sag=0.0):
        th = np.linspace(-np.pi, np.pi, cols, endpoint=False)
        u = Under(on)
        X = tube(u, s.rig, lambda z: s.C[:2], [z + half, z + half * 0.9, z - half * 0.9, z - half], th, np.array([-0.003, gap, gap, -0.003]))
        X[..., 2] -= sag * np.clip(np.cos(th), 0, 1) ** 2
        return weigh(grid(X, True, metric(X, True, TILE), s.rig, PIC[kind]), u)

    def apron(s, on, wide=52, top=0.99, hem=0.22, kind="linen", seed=3, fold=0.012, ease=0.012, cols=30, waist=True):
        """from the waist down, tied behind"""
        th = np.radians(np.linspace(-wide, wide, cols))
        u = Under(on)
        zs = np.r_[np.linspace(top, top - 0.12, 4), np.linspace(top - 0.18, hem, 14)]
        X = tube(u, s.rig, lambda z: s.C[:2], zs, th, ease, hang_from=top, fold=fold, seed=seed, ks=(7, 11, 17))
        X[:, [0, -1]] = X[:, [0, -1]] - 0.006 * np.stack([np.sin(th[[0, -1]]), -np.cos(th[[0, -1]]), 0 * th[[0, -1]]], -1)
        p = weigh(grid(X, False, metric(X, False, TILE), s.rig, PIC[kind]), u)
        return lined(p, 0.003)

    def coif(s, kind="linen", limit=((0, 23), (40, 16), (75, -18), (100, -34), (140, -40), (180, -42)), ease=0.007, **o):
        return cap(s.scalp, s.rig, s.H, lambda t: curve(t, limit), kind, ease=ease, **o)

    def loose_hair(s):
        return s.hair.copy()

    def bun(s, at0=(0, 0.112, 1.585), r=0.042, kind="hair", seed=0):
        c = np.asarray(at0, float)
        a = np.linspace(0, 2 * np.pi, 14, endpoint=False)
        P = np.stack([c[0] + r * 0.62 * np.cos(a), np.full(14, c[1]), c[2] + r * 0.62 * np.sin(a)], 1)
        p = rope(np.r_[P, P[:1]], r * 0.5, s.rig, kind, 7, cap_ends=False)
        q = disc(c - np.array([0, 0.02, 0]), (0, 1, 0), r * 0.8, 0.04, s.rig, kind, 10)
        p = join(p, q)
        p.W[:, s.rig.col["head"]] = 1
        return p

    def drawn_back(s, kind="hair", limit=((0, 21), (25, 18.5), (48, 7), (68, -3), (90, -12), (118, -36), (180, -46)), ease=0.010):
        """hair combed back over the head: strands run from the brow to the nape"""
        p = cap(
            s.scalp,
            s.rig,
            s.H,
            lambda t: curve(t, limit),
            kind,
            ease=lambda f, t: ease * (1 - 0.9 * f**6) + 0.0015 * np.sin(t * 23),
            cols=56,
            rows=13,
            snug=True,
        )
        v = p.V[p.F]
        a = np.arctan2(v[..., 0], v[..., 2] - s.H[2] + 0.06)
        a = np.where(a - a[:, :1] > np.pi, a - 2 * np.pi, np.where(a - a[:, :1] < -np.pi, a + 2 * np.pi, a))
        p.UV = np.stack([a * 0.09 / TILE, (v[..., 1] - 0.35 * v[..., 2]) / TILE], -1)
        return p

    def veil(s, kind="linen", on=None, front=48, seed=5, hem=1.30, fold=0.022, ease=0.010):
        """a cloth laid over the head that falls behind on the shoulders"""
        lim = ((0, 33), (40, 27), (62, 6), (80, -6), (180, -6))
        H = s.H
        top = (
            cap(
                Under(on) if on is not None else s.scalp,
                s.rig,
                H,
                lambda t: curve(t, lim),
                kind,
                cols=60,
                rows=10,
                ease=ease,
                closed=False,
                th=np.radians(np.linspace(front, 360 - front, 60)),
            )
            if False
            else None
        )
        th = np.radians(np.linspace(58, 302, 56))
        u = Under(*([on] if on is not None else []), s.skin.keep(s.skin.centres()[:, 2] > 1.46))
        X = robe_down(u, Under(*s.wear) if s.wear else s.under, H, th, hem, ease, fold, seed)
        p = over(grid(X, False, metric(X, False, TILE), s.rig, PIC[kind]), s.wear, 1.47, 0.012)
        k = s.rig.col
        t = smoothstep(1.52, 1.38, p.V[:, 2])[:, None]
        b = np.zeros_like(p.W)
        b[:, k["head"]] = 1
        c = np.zeros_like(p.W)
        c[:, k["upper_chest"]] = 1
        p.W = b * (1 - t) + c * t
        return lined(p, 0.003)


def robe_down(u, body, H, th, hem, ease, fold, seed):
    """over the crown and then straight down behind: rows from the brow's line back would tear, so it is one dome cut open in front"""
    R = []
    E = []
    n = 11
    el = np.radians(np.r_[np.linspace(88, 0, n)])
    X = []
    for e in el:
        r = fill(np.array([u.out(H, (math.sin(t) * math.cos(e), -math.cos(t) * math.cos(e), math.sin(e)), 0.5) for t in FULL]))
        R.append(np.maximum(taut(r, FULL) if e < 1.2 else around(r, 3), r))
    R = np.array(R)
    R[0] = R[0].mean()
    for _ in range(4):
        R[1:-1] = np.maximum(R[1:-1], (R[:-2] + 2 * R[1:-1] + R[2:]) / 4)
    f = folds(FULL, seed, (7, 12, 17))
    last = R[-1]
    for e, r in zip(el, R):
        q = at(np.mod(th + np.pi, 2 * np.pi) - np.pi, r + ease)
        X.append(H + q[:, None] * np.stack([np.sin(th) * math.cos(e), -np.cos(th) * math.cos(e), np.full(len(th), math.sin(e))], 1))
    zs = np.linspace(H[2] - 0.03, hem, 12)
    w = last
    for i, z in enumerate(zs):
        t = (i + 1) / len(zs)
        b = np.array([body.out(np.array([H[0], H[1], z]), (math.sin(a), -math.cos(a), 0), 0.6) for a in FULL]) if z < 1.44 else np.zeros(96)
        w = np.maximum(w * (0.985 if z > 1.45 else 1.0), b + 0.004)
        w = np.maximum(w, around(w, 3))
        r = w + ease + fold * t * (f - 0.3)
        q = at(np.mod(th + np.pi, 2 * np.pi) - np.pi, r)
        X.append(np.stack([H[0] + q * np.sin(th), H[1] - q * np.cos(th), np.full(len(th), z)], 1))
    X = np.array(X)
    for _ in range(2):
        Y = X.copy()
        Y[1:-1] = (X[:-2] + 2 * X[1:-1] + X[2:]) / 4
        X = Y
    return X


def over(p, worn, below, gap):
    """lies on top of what is worn, below this height"""
    if worn:
        m = p.V[:, 2] < below
        u = Under(*worn)
        p.V[m] = u.clear(p.V[m], gap)
        shape = p.V
        p.N = smooth_normals(p, 6)
    return p


def vertex_normals(p):
    n = np.zeros_like(p.V)
    np.add.at(n, p.F.ravel(), p.N.reshape(-1, 3))
    return n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)


def recut(p, kind, axis="z"):
    q = p.copy()
    V = q.V
    mid = (V.min(0) + V.max(0)) / 2
    d = np.array([0, 0, 1.0]) if axis == "z" else np.asarray(axis, float)
    d = d / np.linalg.norm(d)
    s = np.cross(d, [0, 1, 0])
    s /= np.linalg.norm(s)
    t = np.cross(d, s)
    w = V - mid
    a = np.arctan2(w @ s, w @ t)
    rad = np.hypot(w @ s, w @ t).mean()
    v = w @ d
    f = a[q.F]
    f = np.where(f - f[:, :1] > np.pi, f - 2 * np.pi, np.where(f - f[:, :1] < -np.pi, f + 2 * np.pi, f))
    q.UV = np.stack([f * rad / TILE, v[q.F] / TILE], -1)
    q.P[:] = PIC[kind]
    return q


def wench(w):
    """a townswoman: kirtle, white apron, veil"""
    k = w.kirtle().dyed(1)
    a = [k, w.arms().dyed(1), w.belt(k)]
    w.wear = [k, w.arms()]
    a += [w.apron(k).dyed(2)]
    cf = w.coif().dyed(2)
    a += [cf, w.veil(on=cf).dyed(2), w.head, w.hands, w.shoes]
    return join(*a)


def maid(w):
    """hair drawn back into a braid over the shoulder"""
    k = w.kirtle(seed=4).dyed(1)
    u = Under(k)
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
    b = weigh(braid(path, w.rig), u).dyed(3)
    return join(k, w.arms().dyed(1), w.belt(k), w.drawn_back().dyed(3), b, w.bun().dyed(3), w.head, w.hands, w.shoes)
