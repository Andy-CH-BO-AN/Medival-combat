from women import *

SKIN = {}


class Head:
    """somebody's head and neck, cut from his own model, put on the joint of another"""

    def __init__(s, name, rig, to, scale=1.0, low=-0.17, drop=None, hair=None, face=None):
        r, p = load(name)
        h = r.head["head"]
        o = p.W[:, r.col["head"]] + p.W[:, r.col["neck"]]
        c = p.centres() - h
        m = o[p.F].mean(1) > 0.30
        m &= c[:, 2] > low
        if name == "VillagerMan":
            uv = p.UV.mean(1) % 1
            m = (
                ((uv[:, 0] > 0.5) & (uv[:, 1] > 0.5) | (uv[:, 0] > 0.5) & (uv[:, 1] < 0.5) & ~((uv[:, 0] < 0.75) & (uv[:, 1] < 0.25)))
                & (abs(c[:, 0]) < 0.25)
                & (c[:, 2] > low)
            )
            m &= ~((uv[:, 0] > 0.745) & (uv[:, 0] < 0.806) & (uv[:, 1] > 0.645) & (uv[:, 1] < 0.705))
        s.pic = picture(name).copy()
        s.name = name
        q = p.keep(m)
        if drop is not None:
            q = q.keep(~drop(q, colours(q, s.pic)[:, :3], q.centres() - h))
        q.V = (q.V - h) * scale + to
        if face:
            q.V = bump_field(q.V, [(np.asarray(a) + to, b, c) for a, b, c in face])
        q.N = smooth_normals(q) if face or name == "VikingSoldierA" else q.N
        W = np.zeros((len(q.V), len(rig.bones)))
        z = (q.V - to)[:, 2]
        front = (q.V - to)[:, 1]
        t = smoothstep(-0.02, -0.10, z + np.clip(front, -0.1, 0) * -0.9)
        W[:, rig.col["head"]] = 1 - t
        W[:, rig.col["neck"]] = t
        q.W = W
        s.part = q


def undye(pic, mask, level=0.60, detail=1.0, sat=0.0):
    """takes the colour out where mask is set, keeps light and dark"""
    from scipy.ndimage import gaussian_filter

    g = pic[..., :3].mean(2)
    m = mask.astype(np.float32)
    b = gaussian_filter(g * m, 24) / np.maximum(gaussian_filter(m, 24), 1e-3)
    f = np.clip(g / np.maximum(b, 0.02), 0.35, 1.8) ** detail * level
    out = pic.copy()
    out[..., :3] = np.where(mask[..., None], np.clip(f, 0, 1)[..., None] * np.array([1, 0.985, 0.96]), pic[..., :3])
    return out


def limb(path, rad, rig, share, kind, rows=16, cols=14, seed=0, crease=0.05, bands=0, band=0.006, flat=None, start=0.0):
    """a sleeve or a leg: a tube along joints. share: [(place along it 0..1, {bone: weight})]"""
    P, L = along(np.asarray(path, float), rows)
    t = np.linspace(0, 1, rows)
    r = np.interp(t, *zip(*rad))
    g = np.random.default_rng(seed)
    a = np.linspace(0, 2 * np.pi, cols, endpoint=False)
    T, S, U = frames(P, (0, 1, 0))
    S = np.cross(U, T)
    w = sum(g.uniform(0.5, 1) * np.sin(k * 2 * np.pi * t[:, None] + g.uniform(0, 6.3) + np.sin(a + g.uniform(0, 6.3)) * 1.4) for k in (3, 5, 7)) / 2
    R = r[:, None] * (1 + crease * w)
    if bands:
        q = (t[:, None] * bands + a[None] / (2 * np.pi)) % 1
        R = R + band * (q - 0.5)
    X = P[:, None] + R[..., None] * (np.cos(a)[None, :, None] * S[:, None] + np.sin(a)[None, :, None] * U[:, None])
    p = grid(X, True, metric(X, True, TILE), rig, PIC[kind])
    c = np.repeat(P, cols, 0)
    n = vertex_normals(p)
    if ((p.V - c) * n).sum() < 0:
        p.F = p.F[:, ::-1]
        p.UV = p.UV[:, ::-1]
        p.N = smooth_normals(p, 6)
    k, sh = zip(*share)
    W = np.zeros((rows, len(rig.bones)))
    for b in {b for x in sh for b in x}:
        W[:, rig.col[b]] = np.interp(t, k, [x.get(b, 0) for x in sh])
    p.W = np.repeat(W / W.sum(1, keepdims=True), cols, 0)
    return p


def ball_neck(rig, C, r=0.066, z0=1.34, z1=1.62, y=0.03):
    a = np.linspace(0, 2 * np.pi, 20, endpoint=False)
    X = np.array([[[r * np.cos(b), y + r * np.sin(b), z] for b in a] for z in (z0, z1)])
    return grid(X, True, np.zeros((2, 21, 2)), rig, 0)


def orb(c, r, rig, bone):
    e = np.linspace(-np.pi / 2, np.pi / 2, 8)
    a = np.linspace(0, 2 * np.pi, 12, endpoint=False)
    X = np.asarray(c) + r * np.stack(
        [np.cos(e)[:, None] * np.cos(a), np.cos(e)[:, None] * np.sin(a), np.broadcast_to(np.sin(e)[:, None], (8, 12))], -1
    )
    p = grid(X, True, np.zeros((8, 13, 2)), rig, 0)
    p.W[:, rig.col[bone]] = 1
    return p


def calm(W, rig, keep=0.4):
    """cloth over the shoulder follows the arm only in part, or its corner stands out when the arm is lifted"""
    W = W.copy()
    for x in "lr":
        i = rig.col["upper_arm_" + x]
        g = W[:, i] * (1 - keep)
        W[:, i] -= g
        W[:, rig.col["clavicle_" + x]] += g
    return W


class Man:
    def __init__(s, slim=0.80):
        s.rig, p = load("VillagerMan")
        s.pic = picture("VillagerMan")
        c = p.UV.mean(1) % 1
        u, v = c[:, 0], c[:, 1]
        q = p.centres()
        z = q[:, 2]
        ax = abs(q[:, 0])
        k = s.rig.col
        s.slim = slim
        arm = sum(p.W[:, k[b + x]] for b in ("upper_arm", "lower_arm", "hand", "clavicle") for x in ("_l", "_r"))
        body = np.clip(1 - arm, 0, 1)
        p = p.copy()
        zz = p.V[:, 2]
        f = 1 - (1 - slim) * body * smoothstep(0.70, 0.95, zz) * smoothstep(1.56, 1.40, zz) * (abs(p.V[:, 0]) < 0.45)
        p.V[:, 0] *= f**0.7
        p.V[:, 1] = 0.02 + (p.V[:, 1] - 0.02) * f**1.15
        M = s.M = at_ease(s.rig, 0.20)
        K = lambda m: posed(p.keep(m), M)
        tun = (u < 0.5) & (v > 0.5)
        s.hands = K((u > 0.5) & (v > 0.5) & (ax > 0.5))
        s.trousers = K((u < 0.5) & (v < 0.5) & (z < 1.1))
        s.boots = K((u > 0.5) & (u < 0.75) & (v < 0.25) & (z < 0.6))
        s.tunic = K(tun & (ax < 0.24) & (z > 0.6))
        s.skin = K((u > 0.5) & (v > 0.5) & (ax < 0.3) & (z > 1.2))
        s.cowl = K((z > 1.36) & (z < 1.62) & (ax < 0.2) & (u < 0.5) & (v > 0.5) & (u > 0.18) & (u < 0.33))
        s.head_at = s.rig.head["head"].copy()
        J = lambda b: (M[k[b]] @ np.array([*s.rig.head[b], 1]))[:3]
        s.J = {b: J(b) for b in s.rig.bones}
        s.C = np.array([0, 0.022, 1.29])
        nk = ball_neck(s.rig, s.C)
        nk.W[:, k["neck"]] = 1
        tc = s.tunic.centres()
        s.under = Under(
            join(
                s.tunic.keep((tc[:, 2] < 1.44) & (abs(tc[:, 0]) < 0.150)),
                nk,
                *(orb(s.J["upper_arm_" + x] + np.array([(-0.022 if x == "l" else 0.022), 0, -0.012]), 0.052, s.rig, "upper_arm_" + x) for x in "lr")
            )
        )
        s.scalp = Under(s.skin.keep(s.skin.centres()[:, 2] > 1.52))
        s.H = np.array([0, 0.02, 1.655])
        s.wear = []
        hc = s.hands.centres()
        s.hands = s.hands.keep(
            np.minimum(
                *(
                    np.linalg.norm(hc - s.J["hand_" + x], axis=1)
                    + 2
                    * np.clip(
                        (hc - s.J["hand_" + x])
                        @ (s.J["lower_arm_" + x] - s.J["hand_" + x])
                        / np.linalg.norm(s.J["lower_arm_" + x] - s.J["hand_" + x])
                        - 0.045,
                        0,
                        1,
                    )
                    * 100
                    for x in "lr"
                )
            )
            < 0.3
        )
        ys = [s.leg(x, "wool") for x in "lr"]
        s.low = Under(join(s.tunic.keep(s.tunic.centres()[:, 2] > 0.93), *ys))

    def leg(s, x, kind="wool", rad=((0, 0.088), (0.35, 0.076), (0.5, 0.060), (0.68, 0.063), (0.9, 0.046), (1, 0.047)), end=-0.03, **o):
        h, kn, f = (s.J[b + x].copy() for b in ("upper_leg_", "lower_leg_", "foot_"))
        h = h + np.array([0, 0, 0.03])
        f = f + (kn - f) / np.linalg.norm(kn - f) * end
        return limb(
            [h, kn, f],
            rad,
            s.rig,
            [
                (0, {"hips": 0.6, "upper_leg_" + x: 0.4}),
                (0.12, {"upper_leg_" + x: 1}),
                (0.44, {"upper_leg_" + x: 1}),
                (0.56, {"lower_leg_" + x: 1}),
                (1, {"lower_leg_" + x: 1}),
            ],
            kind,
            **{**dict(rows=16, cols=12, seed=ord(x)), **o}
        )

    def sleeve(
        s, x, kind="wool", rad=((0, 0.030), (0.05, 0.052), (0.10, 0.062), (0.2, 0.066), (0.5, 0.057), (0.75, 0.049), (1, 0.043)), end=0.0, **o
    ):
        a, e, w = (s.J[b + x].copy() for b in ("upper_arm_", "lower_arm_", "hand_"))
        inn = np.array([-0.035 if x == "l" else 0.035, 0, 0.004])
        w = w + (e - w) / np.linalg.norm(e - w) * (0.012 + end)
        return limb(
            [a + inn, a + (e - a) * 0.06, e, w],
            rad,
            s.rig,
            [
                (0, {"clavicle_" + x: 0.7, "upper_arm_" + x: 0.3}),
                (0.13, {"upper_arm_" + x: 1}),
                (0.47, {"upper_arm_" + x: 1}),
                (0.60, {"lower_arm_" + x: 1}),
                (1, {"lower_arm_" + x: 1}),
            ],
            kind,
            **{**dict(rows=20, cols=14, seed=ord(x) + 5, crease=0.06), **o}
        )

    def arms(s, kind="wool", **o):
        return join(s.sleeve("l", kind, **o), s.sleeve("r", kind, **o))

    def legs(s, kind="wool", **o):
        return join(s.leg("l", kind, **o), s.leg("r", kind, **o))

    def shoes(s, top=0.135):
        b = s.boots
        c = b.centres()
        b = b.keep(c[:, 2] < top)
        b = b.copy()
        return b

    def tunic_of(s, kind="wool", hem=0.60, neck=((0, 54), (40, 58), (90, 63), (140, 62), (180, 61)), cols=72, waist=1.0, **o):
        o = {**dict(flare=0.05, fold=0.05, ks=(6, 9, 13, 18), seed=2, rows=(11, 9, 13), taut_dome=True), **o}
        th = np.linspace(-np.pi, np.pi, cols, endpoint=False)
        p = robe(s.under, s.rig, s.C, th, lambda t: curve(t, neck), waist, hem, kind, u_low=s.low, **o)
        a = skirt_weights(p, s.rig, 0.45, 0.95).W.copy()
        b = s.under.weights(p.V)
        only_b = b
        t = smoothstep(0.88, 1.02, p.V[:, 2])[:, None]
        p.W = calm(a * (1 - t) + only_b * t, s.rig)
        return p

    belt = Woman.belt
    apron = Woman.apron
    coif = Woman.coif

    def hat(s, kind, limit, ease, **o):
        return cap(s.scalp, s.rig, s.H, lambda t: curve(t, limit), kind, ease=ease, **o)


def no_helmet(q, c, d):
    """drops the helmet of VikingInfantry and the hair that hung out behind it"""
    sat = (c.max(1) - c.min(1)) / np.maximum(c.max(1), 0.05)
    return (
        (d[:, 2] > 0.105)
        | (d[:, 1] > 0.01)
        | ((sat < 0.34) & (d[:, 1] > -0.09))
        | ((d[:, 2] < -0.03) & ((c.max(1) < 0.36) | (d[:, 1] > -0.045) | (sat < 0.42)))
        | (d[:, 2] < -0.15)
        | ((abs(d[:, 0]) < 0.022) & (d[:, 1] < -0.128) & (d[:, 2] > 0.045))
    )


def no_cloak(q, c, d):
    return (d[:, 2] < -0.055) & ((np.hypot(d[:, 0], d[:, 1]) > 0.115) | (c.max(1) < 0.30))


def collar(m, kind="linen", r=0.073, z0=1.425, z1=1.497):
    """the neck of the shirt under it all: hides where a head was put on"""
    X = []
    th = np.linspace(-np.pi, np.pi, 24, endpoint=False)
    for z, q in ((z0, r * 1.45), (z0 + 0.03, r * 1.12), (z1 - 0.01, r), (z1, r), (z1 - 0.004, r - 0.008), (z0 + 0.02, r - 0.004)):
        X.append(
            np.stack(
                [q * np.sin(th), 0.030 + (1.51 - z) * 0.12 - q * np.cos(th), z + 0.012 * np.abs(np.sin(th)) - 0.012 * np.cos(th) * (z > z0 + 0.02)], 1
            )
        )
    p = grid(np.array(X), True, metric(np.array(X), True, TILE), m.rig, PIC[kind], flip=True)
    p.W[:, m.rig.col["neck"]] = 0.6
    p.W[:, m.rig.col["upper_chest"]] = 0.4
    return p


def anklets(m, kind="leather", z=0.125, r=0.060):
    out = []
    for x in "lr":
        f = m.J["foot_" + x]
        k = m.J["lower_leg_" + x]
        c = f + (k - f) * ((z - f[2]) / (k[2] - f[2]))
        a = np.linspace(0, 2 * np.pi, 16, endpoint=False)
        P = np.stack([c[0] + r * np.cos(a), c[1] + 0.004 + r * 1.05 * np.sin(a), np.full(16, z)], 1)
        q = rope(np.r_[P, P[:1]], 0.013, m.rig, kind, 5, cap_ends=False)
        q.W[:, m.rig.col["lower_leg_" + x]] = 1
        out.append(q)
    return join(*out)


class Worn:
    """what one is wearing so far, layer by layer"""

    def __init__(s, m):
        s.m = m
        s.all = []
        s.outer = None
        s.over = None
        s.fur = None
        s.curl = False

    def on(s, p, dye=0, outer=False):
        s.all.append(p.dyed(dye) if dye else p)
        if outer:
            s.outer = p if s.outer is None else join(s.outer, p)
        return p


def basic(m, head, hem=0.60, dyes=(1, 2), wraps=None, neck=None, **o):
    w = Worn(m)
    t = w.on(m.tunic_of(hem=hem, **o), dyes[0], True)
    w.on(m.arms(), dyes[0], True)
    if wraps:
        up, dn = wraps
        w.on(up, dyes[1])
        w.on(dn)
    else:
        w.on(m.legs(), dyes[1])
    w.on(m.shoes())
    w.on(anklets(m))
    w.on(m.hands)
    w.on(collar(m, neck) if neck else collar(m), dyes[0] if neck else 0)
    w.t = t
    h = head.part.copy()
    h.P[:] = 1
    w.head = w.on(h)
    return w


def skull(m, head):
    return Under(m.skin.keep(m.skin.centres()[:, 2] > 1.52), head.part.keep(head.part.centres()[:, 2] > 1.60))
