"""What the north wears: jerkins, hide coats edged with fleece, broad belts, bracers, tall boots, loose hair."""

from outfits import *


def calf(s, x, z):
    """the middle of her boot at a height, and how far it reaches"""
    c = s.shoes.V
    q = c[(np.sign(c[:, 0]) == np.sign(s.J["foot_" + x][0])) & (abs(c[:, 2] - z) < 0.035)]
    m = (q.min(0) + q.max(0)) / 2
    m[2] = z
    return m, np.percentile(np.linalg.norm(q[:, :2] - m[:2], axis=1), 85)


def her_leg(s, x, kind="wool", end=0, rows=16, cols=12, **o):
    h, kn = s.J["upper_leg_" + x], s.J["lower_leg_" + x]
    top = s.shoes.V[:, 2].max()
    a, _ = calf(s, x, top - 0.05)
    b, _ = calf(s, x, top - 0.16)
    k = kn * 0.45 + np.array([a[0], a[1], kn[2]]) * 0.55
    return limb(
        [h + [0, 0, 0.03], k, a, b],
        ((0, 0.092), (0.35, 0.080), (0.55, 0.066), (0.72, 0.060), (0.86, 0.056), (1, 0.046)),
        s.rig,
        [
            (0, {"hips": 0.6, "upper_leg_" + x: 0.4}),
            (0.12, {"upper_leg_" + x: 1}),
            (0.48, {"upper_leg_" + x: 1}),
            (0.62, {"lower_leg_" + x: 1}),
            (1, {"lower_leg_" + x: 1}),
        ],
        kind,
        rows=rows,
        cols=cols,
        seed=ord(x),
        crease=0.05,
    )


Woman.leg = her_leg


def her_boots(m, kind="leather", wraps=None):
    """her own boots in rougher leather, strapped; or strips of cloth wound over them"""
    b = recut(m.shoes, kind)
    out = [b]
    top = m.shoes.V[:, 2].max()
    for x in "lr":
        bone = "lower_leg_" + x
        if wraps:
            zs = np.linspace(top + 0.015, 0.125, 30)
            A = [calf(m, x, min(z, top - 0.03)) for z in zs]
            P = np.array([a for a, _ in A])
            P[:, 2] = zs
            r = np.array([q for _, q in A]) + 0.007
            t = np.linspace(0, 1, 30)
            d = limb(P, list(zip(t, r)), m.rig, [(0, {bone: 1}), (1, {bone: 1})], wraps, rows=30, cols=14, crease=0.012, bands=8, band=0.009, seed=3)
            out.append(d)
            continue
        for z in (top - 0.02, top - 0.13, top - 0.24, 0.135):
            c, r = calf(m, x, z)
            u = Under(b.keep(np.sign(b.centres()[:, 0]) == np.sign(c[0])))
            a = np.linspace(-np.pi, np.pi, 14, endpoint=False)
            D = np.stack([np.sin(a), -np.cos(a), 0 * a], 1)
            q = np.array([c + d * (u.out(c, d, 0.12) + 0.0015) for d in D])
            h = rope(np.r_[q, q[:1]], 0.0050, m.rig, "leather", 4, cap_ends=False)
            h.W[:] = 0
            h.W[:, m.rig.col[bone]] = 1
            out.append(h)
    return join(*out)


_init = Woman.__init__


def _with_joints(s, face=None):
    _init(s, face)
    k = s.rig.col
    s.J = {b: (s.M[k[b]] @ np.array([*s.rig.head[b], 1]))[:3] for b in s.rig.bones}


Woman.__init__ = _with_joints


def ring(c, axis, r, thick, m, bone, kind="leather", n=14, sides=5):
    axis = axis / np.linalg.norm(axis)
    s = np.cross(axis, [0, 1, 0])
    s /= np.linalg.norm(s)
    t = np.cross(axis, s)
    a = np.linspace(0, 2 * np.pi, n + 1)
    q = rope(c + r * (np.cos(a)[:, None] * s + np.sin(a)[:, None] * t), thick, m.rig, kind, sides, axis, cap_ends=False)
    q.W[:] = 0
    q.W[:, m.rig.col[bone]] = 1
    return q


def boots(m, kind="leather", top=0.10, wide=1.0, cuff=None, seed=0):
    out = []
    for x in "lr":
        kn, f = m.J["lower_leg_" + x], m.J["foot_" + x]
        d = f - kn
        b = "lower_leg_" + x
        P = [kn + d * top, kn + d * 0.55, f - d * 0.01]
        out.append(
            limb(
                P,
                ((0, 0.071 * wide), (0.12, 0.068 * wide), (0.40, 0.066 * wide), (0.80, 0.052 * wide), (1, 0.055 * wide)),
                m.rig,
                [(0, {b: 1}), (1, {b: 1})],
                kind,
                rows=16,
                cols=14,
                seed=seed + ord(x),
                crease=0.045,
            )
        )
        for t, r in ((0.30, 0.069), (0.52, 0.064), (0.80, 0.056)):
            out.append(ring(kn + d * t, d, r * wide, 0.0055, m, b, "leather", 12, 4))
        if cuff:
            out.append(ring(kn + d * top, d, 0.066 * wide, 0.014, m, b, cuff, 12, 6))
        else:
            out.append(ring(kn + d * top, d, 0.069 * wide, 0.007, m, b, "leather", 12, 4))
    return join(*out)


def girth(p, a, b, ts):
    """how thick the sleeve p is along a..b"""
    d = b - a
    L = np.linalg.norm(d)
    d = d / L
    q = p.V - a
    t = q @ d / L
    r = np.linalg.norm(q - (q @ d)[:, None] * d, axis=1)
    return [np.percentile(r[(abs(t - x) < 0.09) & (r < 0.12)], 88) if ((abs(t - x) < 0.09) & (r < 0.12)).any() else 0.05 for x in ts]


def bracers(m, sleeves, kind="leather", a=0.34, b=0.97, fur=None):
    out = []
    for x in "lr":
        e, h = m.J["lower_arm_" + x], m.J["hand_" + x]
        d = h - e
        side = sleeves.keep(np.sign(sleeves.centres()[:, 0]) == np.sign(e[0]))
        ts = np.linspace(a, b, 5)
        r = np.array(girth(side, e, h, ts)) + 0.0035
        bone = "lower_arm_" + x
        out.append(
            limb(
                [e + d * a, e + d * (a + b) / 2, e + d * b],
                list(zip((ts - a) / (b - a), r)),
                m.rig,
                [(0, {bone: 1}), (1, {bone: 1})],
                kind,
                rows=9,
                cols=14,
                seed=3,
                crease=0.02,
            )
        )
        for t in (0.12, 0.5, 0.88):
            out.append(ring(e + d * (a + (b - a) * t), d, np.interp(t, (ts - a) / (b - a), r) + 0.0015, 0.0045, m, bone, "leather", 12, 4))
    return join(*out)


def torso(m, kind, **o):
    return m.tunic_of(kind, **o) if isinstance(m, Man) else m.kirtle(kind, **o)


def jerkin(m, w, kind="leather", hem=0.76, gap=0.009, neck=None, seed=31, flare=0.006, fold=0.026):
    """sleeveless, over the tunic"""
    neck = neck or (
        ((0, 44), (30, 50), (60, 60), (90, 64), (140, 62), (180, 60))
        if isinstance(m, Man)
        else ((0, 40), (25, 48), (55, 62), (90, 71), (140, 64), (180, 61))
    )
    p = torso(m, kind, hem=hem, neck=neck, flare=flare, fold=fold, seed=seed, loose=0.012, low_ease=0.020, rows=(10, 9, 8), cols=60)
    u = Under(w.t)
    p.V = u.clear(p.V, gap)
    X = p.V.reshape(-1, 60, 3)
    p.N = smooth_normals(p, 6)
    e = join(*(weigh(rope(np.r_[X[i], X[i][:1]], 0.0055, m.rig, "leather", 4, cap_ends=False), Under(p)) for i in (0, -1)))
    q = join(lined(p, 0.004), e)
    q.X = X
    return q


def lacing(m, on, top=1.31, low=1.03, half=0.020, n=7, thick=0.0028, kind="leather"):
    """a slit down the front drawn together with a thong"""
    u = Under(on)
    C = np.array([0, m.C[1], 0])
    f = lambda x, z: (lambda c, d: c + d * (u.out(c, d) + 0.003))(np.array([0, m.C[1], z]), np.array([x, -0.13, 0]) / np.hypot(x, 0.13))
    z = np.linspace(top, low, n)
    a = [f(half * (1 if i % 2 else -1), q) for i, q in enumerate(z)]
    b = [f(-half * (1 if i % 2 else -1), q) for i, q in enumerate(z)]
    s = [rope(along(np.array([f(0, q) for q in np.linspace(top + 0.02, low - 0.03, 12)]), 12)[0], 0.0042, m.rig, "steel", 4)]
    s[0].P[:] = PIC["leather"]
    return weigh(join(rope(np.array(a), thick, m.rig, kind, 4), rope(np.array(b), thick, m.rig, kind, 4), *s), u)


def broad(m, on, half=0.042, z=1.0, studs=True, kind="leather"):
    """a hand wide, with a buckle and studs"""
    b = m.belt(on, z=z, half=half, gap=0.007, kind=kind, cols=44)
    u = Under(b)
    out = [b]
    for q in (z + half * 0.93, z - half * 0.93):
        th = np.linspace(-np.pi, np.pi, 44, endpoint=False)
        c = np.array([0, m.C[1], q])
        P = np.array([c + np.array([math.sin(t), -math.cos(t), 0]) * (u.out(c, np.array([math.sin(t), -math.cos(t), 0])) + 0.001) for t in th])
        out.append(weigh(rope(np.r_[P, P[:1]], 0.0045, m.rig, "leather", 4, cap_ends=False), u))

    def spot(a, q, r, deep, kind, s=6):
        d = np.array([math.sin(a), -math.cos(a), 0])
        c = np.array([0, m.C[1], q])
        return weigh(disc(c + d * (u.out(c, d) - 0.001), d, r, deep, m.rig, kind, s), u)

    out.append(spot(0, z, half * 0.72, 0.010, "bronze", 10))
    if studs:
        out += [spot(math.radians(a), z, 0.008, 0.005, "bronze") for a in (-72, -54, -36, 36, 54, 72)]
    return join(*out)


def coat(m, w, kind="hide", hem=0.52, gape=15, seed=41, flare=0.012, fold=0.05, cols=62, neck=None):
    """open in front; X holds its rows for the edging"""
    neck = neck or (
        ((0, 52), (40, 56), (90, 63), (140, 62), (180, 60)) if isinstance(m, Man) else ((0, 50), (30, 58), (90, 71), (140, 64), (180, 61))
    )
    th = np.radians(np.linspace(gape, 360 - gape, cols))
    t = np.mod(th + np.pi, 2 * np.pi) - np.pi
    u = Under(w.t) if w.over is None else Under(w.t, w.over)
    p = robe(
        u,
        m.rig,
        m.C,
        t,
        lambda x: curve(np.mod(x + np.pi, 2 * np.pi) - np.pi, neck),
        1.0,
        hem,
        kind,
        closed=False,
        loose=0.014,
        flare=flare,
        fold=fold,
        seed=seed,
        ks=(6, 9, 14),
        rows=(10, 9, 14),
        low_ease=0.022,
        taut_dome=isinstance(m, Man),
    )
    p.V = u.clear(p.V, 0.010)
    p.N = smooth_normals(p, 6)
    a = skirt_weights(p, m.rig, 0.45, 0.96).W.copy()
    b = u.weights(p.V)
    s = smoothstep(0.88, 1.02, p.V[:, 2])[:, None]
    p.W = a * (1 - s) + b * s
    p.X = p.V.reshape(-1, cols, 3).copy()
    return p


def coat_sleeves(m, kind="hide", more=1.20, end=-0.015):
    if isinstance(m, Man):
        return m.arms(
            kind,
            rad=tuple((t, r * more) for t, r in ((0, 0.028), (0.05, 0.046), (0.10, 0.056), (0.2, 0.060), (0.5, 0.054), (0.75, 0.050), (1, 0.046))),
            end=0.012,
        )
    q = m.arms(kind, puff=0.011)
    return q


def fleeced(m, w, c, sleeves, length=0.030, seed=4, collar=0.030):
    """the wool side showing at every edge, the collar turned out"""
    u = Under(c)
    X = c.X
    out = [
        trim(m, X[3:, 0], u, length, 0.021, 0.006, seed, share=0.85),
        trim(m, X[3:, -1], u, length, 0.021, 0.006, seed + 1, share=0.85),
        trim(m, X[-1], u, length, 0.021, 0.006, seed + 2, share=0.7),
    ]
    P = np.concatenate([X[5:0:-1, 0], X[0], X[1:6, -1]])
    n = np.array([p_ - np.array([0, m.C[1], p_[2]]) for p_ in P])
    n /= np.linalg.norm(n, axis=1, keepdims=True)
    out.append(roll(P + n * 0.012 + [0, 0, -0.006], m.rig, collar, length * 1.2, 0.022, seed + 3, u, False, share=0.75, lift=0.45))
    for x in "lr":
        e, h = m.J["lower_arm_" + x], m.J["hand_" + x]
        d = h - e
        s = sleeves.keep(np.sign(sleeves.centres()[:, 0]) == np.sign(e[0]))
        r = girth(s, e, h, [0.92])[0]
        g = ring(e + d * 0.93, d, r, 0.010, m, "lower_arm_" + x, "fur", 12, 5)
        l = locks(g, m.rig, 0, length * 0.8, 0.018, 0.5, seed + 5, share=0.6)
        out += [g, l]
    return join(*out)


def tresses(m, w, n=44, length=0.36, seed=0, a=(78, 282), e=(-18, 34), wide=0.050, wave=0.012, H=None, gap=0.010):
    """loose hair behind the ears and down the back: long cards"""
    g = np.random.default_rng(seed)
    H = m.H if H is None else H
    s = m.scalp
    u = Under(w.outer)
    k = m.rig.col
    V = []
    Nn = []
    W = []
    UVs = []
    F = []
    K = 7
    j = 0
    for i in range(n):
        t = math.radians(g.uniform(*a))
        el = math.radians(e[0] + (e[1] - e[0]) * g.random() ** 1.5)
        d = np.array([math.sin(t) * math.cos(el), -math.cos(t) * math.cos(el), math.sin(el)])
        r = s.out(H, d, 0.5)
        r = r if r > 0.05 else 0.10
        p = H + d * (r + 0.006)
        L = length * g.uniform(0.75, 1.1)
        out = np.array([math.sin(t), -math.cos(t), 0])
        P = [p]
        q = p.copy()
        v = d * 0.25 + np.array([0, 0.0, -1.0])
        ph = g.uniform(0, 6.3)
        rmax = 0.112 + 0.012 * g.random()
        for h in range(1, K):
            q = q + v / np.linalg.norm(v) * (L / (K - 1))
            rr = np.hypot(q[0], q[1] - H[1])
            v = np.array([0, 0, -1.0]) + out * (0.35 if rr < rmax and q[2] > H[2] - 0.10 else -0.10 if q[2] > H[2] - 0.22 and rr > 0.085 else 0.0)
            P.append(q + out * wave * math.sin(ph + h * 1.5))
        P = np.array(P)
        low = P[:, 2] < H[2] - 0.12
        P[low] = u.clear(P[low], gap + 0.006 * g.random())
        side = np.cross(out, [0, 0, 1.0])
        c = g.integers(cloth.CARDS // 2, cloth.CARDS)
        ww = wide * g.uniform(0.8, 1.2)
        fl = g.random() < 0.5
        for h in range(K):
            for y in (-1, 1):
                V.append(P[h] + side * y * ww / 2 - out * 0.010 * abs(y) + out * g.normal(0, 0.001))
                z = 0.55 * out + 0.0
                nn = out + side * y * 0.35 + np.array([0, 0, 0.25])
                Nn.append(nn / np.linalg.norm(nn))
                z = P[h][2] - H[2]
                tt = smoothstep(-0.10, -0.22, z)
                x = np.zeros(len(k))
                x[k["head"]] = 1 - tt
                x[k["upper_chest"]] = tt
                W.append(x)
                uu = (y + 1) / 2
                uu = 1 - uu if fl else uu
                UVs.append(((c + 0.02 + 0.96 * uu) / cloth.CARDS, 0.02 + 0.97 * h / (K - 1)))
        for h in range(K - 1):
            b = j + 2 * h
            F += [(b, b + 2, b + 1), (b + 1, b + 2, b + 3)]
        j += 2 * K
    V, Nn, W, UVs, F = map(np.array, (V, Nn, W, UVs, F))
    p = Part(V, F, UVs[F], Nn[F], W, np.full(len(F), PIC["tuft"]))
    tv = V[F]
    c = np.cross(tv[:, 1] - tv[:, 0], tv[:, 2] - tv[:, 0])
    bad = (c * p.N.mean(1)).sum(1) < 0
    p.F[bad] = p.F[bad][:, ::-1]
    p.UV[bad] = p.UV[bad][:, ::-1]
    p.N[bad] = p.N[bad][:, ::-1]
    b = p.copy()
    b.V = b.V - 0.002 * np.repeat(Nn.reshape(-1, 2, 3).mean(1), 2, 0)
    b.F = b.F[:, ::-1]
    b.UV = b.UV[:, ::-1]
    b.N = -b.N[:, ::-1] * np.array([1, 1, -1.0]) * 0.6 + np.array([0, -0.5, 0.45])
    b.N /= np.linalg.norm(b.N, axis=2, keepdims=True)
    return join(p, b)


def skull_braid(m, start=28, elev=20, end=172, low=8, rise=26, thick=0.0095, lift=0.013, tail=0.0, w=None, seed=0):
    """plaited close to the head, from the brow round to the back"""
    P = []
    for q in np.linspace(0, 1, 14):
        t = math.radians(start + (end - start) * q)
        e = math.radians(elev + (low - elev) * q + rise * math.sin(q * np.pi))
        d = np.array([math.sin(t) * math.cos(e), -math.cos(t) * math.cos(e), math.sin(e)])
        r = m.scalp.out(m.H, d, 0.5)
        P.append(m.H + d * (r + lift))
    p = braid(np.array(P), m.rig, thick, 30, taper=0.2)
    p.W[:] = 0
    p.W[:, m.rig.col["head"]] = 1
    return p


def strands(p, rig, n, length, width, way, lift=0.0035, seed=0, K=5, part=None):
    """cards of long hair that lie along the sheet p, following it from step to step. way(points): where the hair is combed to"""
    g = np.random.default_rng(seed)
    q = p if part is None else p.keep(part)
    t = q.V[q.F]
    a = np.linalg.norm(np.cross(t[:, 1] - t[:, 0], t[:, 2] - t[:, 0]), axis=1)
    f = g.choice(len(a), n, p=a / a.sum())
    b = g.dirichlet((1, 1, 1), n)
    at0 = (t[f] * b[..., None]).sum(1)
    tree = BVHTree.FromPolygons(p.V.tolist(), p.F.tolist())
    mid = np.array([0, 0.02, 1.60])
    L = length * g.uniform(0.7, 1.25, n)
    w = width * g.uniform(0.7, 1.3, n)
    off = lift * g.uniform(0.4, 1.7, n)
    dr = g.normal(0, 0.16, n)
    V = []
    M = []
    cur = at0.copy()
    for h in range(K):
        N = np.empty((n, 3))
        for i in range(n):
            c, nn, _, _ = tree.find_nearest(Vector(cur[i]))
            nn = np.array(nn)
            nn = nn if nn @ (np.array(c) - mid) > 0 else -nn
            N[i] = nn
            cur[i] = np.array(c) + nn * off[i] * (1 if h < K - 1 else 0.4)
        d = way(cur)
        d = d - N * (d * N).sum(1, keepdims=True)
        d /= np.maximum(np.linalg.norm(d, axis=1, keepdims=True), 1e-6)
        s = np.cross(N, d)
        d = d + s * dr[:, None]
        s = np.cross(N, d)
        s /= np.linalg.norm(s, axis=1, keepdims=True)
        for k in (-1, 1):
            V.append(cur + s * (k * w / 2)[:, None] - N * (w * 0.07)[:, None])
            M.append(N + s * (k * 0.22))
        cur = cur + d * (L / (K - 1))[:, None]
    P = np.stack(V, 1)
    M = np.stack(M, 1)
    M /= np.linalg.norm(M, axis=2, keepdims=True)
    T = np.array([x for h in range(K - 1) for x in ((2 * h, 2 * h + 2, 2 * h + 1), (2 * h + 1, 2 * h + 2, 2 * h + 3))])
    c = g.integers(cloth.CARDS // 2, cloth.CARDS, n)
    UV = np.stack(
        [(c[:, None] + 0.02 + 0.96 * np.tile([0, 1], K)) / cloth.CARDS, np.broadcast_to(np.repeat(np.linspace(0.02, 0.99, K), 2), (n, 2 * K))], -1
    )
    F = (np.arange(n)[:, None, None] * 2 * K + T[None]).reshape(-1, 3)
    r = Part(
        P.reshape(-1, 3),
        F,
        UV[:, T].reshape(-1, 3, 2),
        M[:, T].reshape(-1, 3, 3),
        np.zeros((n * 2 * K, len(rig.bones))),
        np.full(len(F), PIC["tuft"]),
    )
    r.W[:, rig.col["head"]] = 1
    t = r.V[r.F]
    x = np.cross(t[:, 1] - t[:, 0], t[:, 2] - t[:, 0])
    bad = (x * r.N.mean(1)).sum(1) < 0
    r.F[bad] = r.F[bad][:, ::-1]
    r.UV[bad] = r.UV[bad][:, ::-1]
    r.N[bad] = r.N[bad][:, ::-1]
    return r


def combed(m, w, seed=0, share=1.0):
    """hair drawn back from the brow: a cap, and strands lying on it that break its surface and its edge"""
    p = m.drawn_back()
    w.on(p, 3)
    nape = np.array([0, 0.125, 1.555])
    way = lambda q: nape - q + np.array([0, 0.10, 0.06]) * smoothstep(0.02, -0.10, q[:, 1])[:, None]
    c = p.centres()
    rim = c[:, 2] - m.H[2] < 0.075 - 0.9 * (c[:, 1] - m.H[1] + 0.09)
    w.on(strands(p, m.rig, int(150 * share), 0.105, 0.022, way, 0.0040, seed + 1), 3)
    w.on(strands(p, m.rig, int(90 * share), 0.075, 0.014, way, 0.0030, seed + 2, part=rim & (c[:, 1] < 0.03)), 3)
    return p
