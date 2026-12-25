"""More to wear: robes and cloaks, caps, hoods, fur, braids, brooches."""

from wear import *
import cloth

ORDER = list(cloth.KINDS)
PIC = {k: i + 10 for i, k in enumerate(ORDER)}
TILE = 0.45
_p = {}


def pics(*own):
    a = [None] * (10 + len(ORDER))
    for i, o in enumerate(own):
        a[i] = o
    for k, i in PIC.items():
        if k not in _p:
            _p[k] = cloth.KINDS[k]()
        a[i] = _p[k]
    return a


def fill(r):
    r = np.where(r < 0.02, np.nan, r)
    ok = ~np.isnan(r)
    return np.interp(np.arange(len(r)), np.flatnonzero(ok), r[ok], period=len(r)) if ok.any() else np.zeros(len(r))


FULL = np.linspace(-np.pi, np.pi, 96, endpoint=False)


def at(th, r, on=FULL):
    return np.interp(th, np.r_[on, np.pi], np.r_[r, r[0]], period=2 * np.pi) if len(r) == len(on) else r


def curve(th, pts):
    """a value for each angle from the front: pts = [(degrees from the front, value)], both sides alike"""
    a, b = zip(*pts)
    return np.interp(np.degrees(np.abs(th)), a, b)


def robe(
    u,
    rig,
    C,
    th,
    neck,
    waist,
    hem,
    kind,
    closed=True,
    loose=0.006,
    hang=None,
    flare=0.1,
    fold=0.03,
    seed=1,
    ks=(5, 8, 13, 17),
    rows=(9, 9, 20),
    u_low=None,
    pull=3,
    low_ease=0.010,
    taut_dome=False,
    hem_of=None,
    gather=0.0,
):
    """a dome over the shoulders from the neck (elevations by angle), a barrel to the waist, and from there it hangs to the hem"""
    u_low = u_low or u
    C = np.asarray(C, float)
    R = []
    K = []
    lim = neck(FULL)
    for f in np.linspace(1, 0, rows[0]):
        r = fill(
            np.array([u.out(C, (math.sin(t) * math.cos(e), -math.cos(t) * math.cos(e), math.sin(e))) for t, e in zip(FULL, np.radians(lim * f))])
        )
        r = taut(r, FULL) if taut_dome else np.maximum(r, around(r, 2))
        R.append(r)
        K.append(np.radians(lim * f))
    R = np.array(R)
    for _ in range(pull):
        R[1:-1] = np.maximum(R[1:-1], (R[:-2] + 2 * R[1:-1] + R[2:]) / 4)
    R += loose
    R = np.array([at(th, r) for r in R])
    E = np.array([at(th, k) for k in K])
    D = np.stack([np.sin(th) * np.cos(E), -np.cos(th) * np.cos(E), np.sin(E)], -1)
    X = [C + R[..., None] * D]
    m = lambda z: C[:2]
    if waist is not None:
        zs = np.linspace(C[2], waist, rows[1])[1:]
        X.append(tube(u, rig, m, zs, th, loose, seed=seed, ks=ks))
        top = waist
    else:
        top = C[2]
    n = rows[2]
    zz = np.r_[np.linspace(top - 0.03, top - 0.14, 4), np.linspace(top - 0.19, hem, n - 4)] if waist is not None else np.linspace(top - 0.03, hem, n)
    X.append(
        tube(
            u_low,
            rig,
            m,
            zz,
            th,
            np.full(len(zz), low_ease),
            hang_from=top - 0.02 if hang is None else hang,
            flare=flare,
            fold=fold,
            seed=seed,
            ks=ks,
            drop=hem_of,
        )
    )
    X = np.concatenate(X)
    a = rows[0] - 1
    b = len(X) - n + 4
    for _ in range(3):
        Y = X.copy()
        Y[a:b] = (X[a - 1 : b - 1] + 2 * X[a:b] + X[a + 1 : b + 1]) / 4
        X = Y
    return grid(X, closed, metric(X, closed, TILE), rig, PIC[kind])


def only(p, rig, **share):
    """moves the weight of the arms to the chest: a cloak does not follow them"""
    k = rig.col
    W = p.W
    to = k["upper_chest"] if "upper_chest" in k else k["chest"]
    for b, i in k.items():
        if b.startswith(("upper_arm", "lower_arm", "hand", "thumb", "index", "middle", "ring", "pinky")):
            W[:, to] += W[:, i]
            W[:, i] = 0
        if b.startswith("clavicle"):
            W[:, to] += W[:, i] * 0.4
            W[:, i] *= 0.6
    return p


def cloak_weights(p, rig, under, top):
    """shoulders above; from the seat down it hangs from the hips and goes a little with the legs"""
    W = under.weights(p.V)
    q = p.copy()
    q.W = W
    only(q, rig)
    z = p.V[:, 2]
    k = rig.col
    H = np.zeros_like(W)
    t = smoothstep(top - 0.05, top - 0.55, z)
    leg = smoothstep(top - 0.35, top - 1.0, z) * 0.5
    L = smoothstep(-0.12, 0.12, p.V[:, 0])
    back = k["spine"]
    H[:, k["hips"]] = 1 - leg
    H[:, k["upper_leg_l"]] = leg * L
    H[:, k["upper_leg_r"]] = leg * (1 - L)
    U = np.zeros_like(W)
    U[:, k["chest"]] = 1
    mid = smoothstep(top + 0.12, top - 0.05, z)
    q.W = (q.W * (1 - mid[:, None]) + U * mid[:, None]) * (1 - t[:, None]) + H * t[:, None]
    return q


def cap(u, rig, C, limit, kind, cols=48, rows=12, ease=0.006, bone="head", dome=None, smooth=4, closed=True, th=None, snug=False):
    """cloth over the head from the crown down to the elevation limit(angle) in degrees"""
    C = np.asarray(C, float)
    th = np.linspace(-np.pi, np.pi, cols, endpoint=False) if th is None else th
    lim = limit(FULL)
    R = []
    K = []
    for f in np.linspace(0, 1, rows):
        e = np.radians(89 - (89 - lim) * f)
        r = fill(np.array([u.out(C, (math.sin(t) * math.cos(a), -math.cos(t) * math.cos(a), math.sin(a)), 0.5) for t, a in zip(FULL, e)]))
        hug = r
        R.append(np.maximum(r, around(r, 3)))
        K.append(e)
    R = np.array(R)
    R[0] = R[0].mean()
    for _ in range(smooth):
        R[1:] = np.maximum(R[1:], np.r_[(R[:-2] + 2 * R[1:-1] + R[2:]) / 4, R[-1:]])
    f = np.linspace(0, 1, rows)[:, None]
    e = ease(f, FULL[None]) if callable(ease) else ease
    R = R + e
    if snug:
        R[-1] = hug + 0.0015
        R[-2] = np.maximum(hug + 0.004, R[-2] * 0.4 + 0.6 * (hug + 0.006))
    R = np.array([at(th, r) for r in R])
    E = np.array([at(th, k) for k in K])
    X = C + R[..., None] * np.stack([np.sin(th) * np.cos(E), -np.cos(th) * np.cos(E), np.sin(E)], -1)
    p = grid(X, closed, metric(X, closed, TILE), rig, PIC[kind])
    p.W[:, rig.col[bone]] = 1
    p.X = X
    return p


def weigh(p, under):
    p.W = under.weights(p.V)
    return p


def along(path, n):
    d = np.r_[0, np.cumsum(np.linalg.norm(np.diff(path, axis=0), axis=1))]
    t = np.linspace(0, d[-1], n)
    return np.stack([np.interp(t, d, path[:, k]) for k in range(3)], 1), d[-1]


def frames(P, up=(0, 0, 1)):
    T = np.gradient(P, axis=0)
    T /= np.linalg.norm(T, axis=1, keepdims=True)
    S = np.cross(T, np.asarray(up, float) + 1e-6)
    S /= np.maximum(np.linalg.norm(S, axis=1, keepdims=True), 1e-9)
    return T, S, np.cross(S, T)


def rope(P, rad, rig, kind, sides=6, up=(0, 1, 0), cap_ends=True):
    """a round thing along a path; rad may change on the way"""
    n = len(P)
    rad = np.broadcast_to(rad, n)
    T, S, U = frames(P, up)
    a = np.linspace(0, 2 * np.pi, sides, endpoint=False)
    X = P[:, None] + rad[:, None, None] * (np.cos(a)[None, :, None] * S[:, None] + np.sin(a)[None, :, None] * U[:, None])
    if cap_ends:
        X = np.concatenate([np.repeat(P[:1, None], sides, 1), X, np.repeat(P[-1:, None], sides, 1)])
    uv = metric(X, True, TILE)
    p = grid(X, True, uv, rig, PIC[kind])
    c = p.V[p.F].mean(1)
    i = np.argmin(((c[:, None] - P[None]) ** 2).sum(2), 1)
    out = ((c - P[i]) * np.cross(p.V[p.F[:, 1]] - p.V[p.F[:, 0]], p.V[p.F[:, 2]] - p.V[p.F[:, 0]])).sum()
    if out < 0:
        p.F = p.F[:, ::-1]
        p.UV = p.UV[:, ::-1]
        p.N = smooth_normals(p, 6)
    return p


def braid(path, rig, thick=0.016, rows=34, kind="hair", turns=None, taper=0.55):
    """three strands laid over each other"""
    P, L = along(np.asarray(path, float), rows)
    T, S, U = frames(P, (0, 1, 0))
    turns = turns or L / 0.075
    t = np.linspace(0, 1, rows)
    w = thick * (1 - taper * t**1.5)
    out = []
    for k in range(3):
        a = 2 * np.pi * (t * turns + k / 3)
        Q = P + S * (np.sin(a) * w * 0.75)[:, None] + U * (np.sin(2 * a) * w * 0.38)[:, None]
        out.append(rope(Q, w * 0.62, rig, kind, 5, (0, 1, 0)))
    end, _ = along(np.array([P[-1], P[-1] + T[-1] * 0.05]), 4)
    out.append(rope(end, np.array([0.5, 0.75, 0.6, 0.15]) * thick * 0.7, rig, kind, 5))
    p = join(*out)
    return p


def locks(p, rig, rows, length, width, lift=0.35, seed=0, every=1.0, kind="tuft", down=None, curl=0.16, share=1.0, wide=2.0, lay=0.145, long=False):
    """fur: little cards of loose hair lying over each other all over the sheet p, lit like the sheet they grow from"""
    g = np.random.default_rng(seed)
    width = width * wide
    t = p.V[p.F]
    a = np.linalg.norm(np.cross(t[:, 1] - t[:, 0], t[:, 2] - t[:, 0]), axis=1) / 2
    n = max(12, int(a.sum() / (length * width * lay) * share))
    f = g.choice(len(a), n, p=a / a.sum())
    b = g.dirichlet((1, 1, 1), n)
    at0 = (t[f] * b[..., None]).sum(1)
    N = (p.N[f] * b[..., None]).sum(1)
    N /= np.linalg.norm(N, axis=1, keepdims=True)
    W = (p.W[p.F[f]] * b[..., None]).sum(1)
    d = np.tile(np.array([0, 0, -1.0]), (n, 1)) if down is None else down(at0, N)
    d = d + g.normal(0, 0.30, (n, 3))
    d -= N * (d * N).sum(1, keepdims=True)
    d /= np.maximum(np.linalg.norm(d, axis=1, keepdims=True), 1e-6)
    s = np.cross(N, d)
    L = length * g.uniform(0.6, 1.35, n)
    w = width * g.uniform(0.7, 1.3, n)
    up = lift * g.uniform(0.25, 1.0, n)
    bend = g.normal(0, curl, n)
    roll = g.normal(0, 0.22, n)
    pts = []
    nor = []
    c0 = g.integers(0, cloth.CARDS // 2, n) + (cloth.CARDS // 2 if long else 0)
    m = g.random(n) < 0.5
    for q in (0, 0.5, 1):
        c = at0 + d * (L * q)[:, None] + N * (L * up * q * (1 - 0.45 * q) - 0.003 * (q == 0))[:, None] + s * (L * bend * q * q)[:, None]
        for k in (-1, 1):
            pts.append(c + s * (k * w / 2)[:, None] + N * (k * roll * w / 2 - w * 0.10)[:, None])
            nor.append(N + s * (k * 0.12) - d * 0.06)
    P = np.stack(pts, 1)
    M = np.stack(nor, 1)
    M /= np.linalg.norm(M, axis=2, keepdims=True)
    T = np.array([(0, 2, 1), (1, 2, 3), (2, 4, 3), (3, 4, 5)])
    us = np.where(m[:, None], np.array([0, 1] * 3), np.array([1, 0] * 3))
    UVp = np.stack([(c0[:, None] + 0.02 + 0.96 * us) / cloth.CARDS, np.broadcast_to(np.array([0.02, 0.02, 0.5, 0.5, 0.99, 0.99]), (n, 6))], -1)
    F = (np.arange(n)[:, None, None] * 6 + T[None]).reshape(-1, 3)
    r = Part(P.reshape(-1, 3), F, UVp[:, T].reshape(-1, 3, 2), M[:, T].reshape(-1, 3, 3), np.repeat(W, 6, 0), np.full(len(F), PIC[kind]))
    t = r.V[r.F]
    c = np.cross(t[:, 1] - t[:, 0], t[:, 2] - t[:, 0])
    bad = (c * r.N.mean(1)).sum(1) < 0
    if bad.mean() > 0.5:
        r.F = r.F[:, ::-1]
        r.UV = r.UV[:, ::-1]
        r.N = r.N[:, ::-1]
    return r


def roll(path, rig, rad, length, width, seed=0, under=None, closed=True, kind="tuft", down=None, share=1.0, lift=0.5):
    """a trim of fur along a path"""
    P = np.asarray(path, float)
    if closed:
        P = np.r_[P, P[:1]]
    P, _ = along(P, max(8, len(path)))
    c = rope(P, rad, rig, "fur", 6, cap_ends=False)
    if under is not None:
        weigh(c, under)
    return join(c, locks(c, rig, 0, length, width, lift, seed, kind=kind, down=down, share=share))


def disc(at0, n, rad, deep, rig, kind="bronze", sides=12, oval=1.0, up=(0, 0, 1)):
    n = np.asarray(n, float)
    n /= np.linalg.norm(n)
    s = np.cross(up, n)
    s /= np.linalg.norm(s)
    t = np.cross(n, s)
    a = np.linspace(0, 2 * np.pi, sides, endpoint=False)
    X = []
    for q, h in ((1, 0), (1, 0.45), (0.72, 0.9), (0.35, 1.05), (0.001, 1.1)):
        X.append(at0 + n * deep * h + rad * q * (np.cos(a)[:, None] * s + np.sin(a)[:, None] * t * oval))
    X = np.array(X)
    p = grid(X, True, metric(X, True, TILE), rig, PIC[kind])
    if (p.N.mean((0, 1)) @ n) < 0:
        p.F = p.F[:, ::-1]
        p.UV = p.UV[:, ::-1]
        p.N = smooth_normals(p, 6)
    return p


def beads(path, rig, n, rad, kind="bead"):
    P, _ = along(np.asarray(path, float), n)
    out = []
    for i, c in enumerate(P):
        q = disc(c, (0, -1, 0), rad * (1 if i % 3 else 1.35), rad * 1.0, rig, "bronze" if i % 4 == 0 else kind, 6)
        out.append(q)
    return join(*out)


def box(c, size, rig, kind, turn=np.eye(3), soft=0.75):
    """a small bag or sheath: a box whose far faces are drawn in"""
    x, y, z = np.asarray(size) / 2
    X = []
    for f, k in ((0.001, 1), (soft, 1), (1, 0.55), (1, -0.35), (soft * 0.9, -1), (0.001, -1)):
        a = np.linspace(0, 2 * np.pi, 8, endpoint=False) + np.pi / 8
        q = np.stack(
            [np.sign(np.cos(a)) * np.abs(np.cos(a)) ** 0.6 * x * f, np.sign(np.sin(a)) * np.abs(np.sin(a)) ** 0.6 * y * f, np.full(8, z * k)], 1
        )
        X.append(np.asarray(c) + q @ np.asarray(turn).T)
    X = np.array(X)
    p = grid(X, True, metric(X, True, TILE), rig, PIC[kind])
    o = ((p.centres() - np.asarray(c)) * p.N.mean(1)).sum()
    if o < 0:
        p.F = p.F[:, ::-1]
        p.UV = p.UV[:, ::-1]
        p.N = smooth_normals(p, 6)
    return p
