"""Clothes, made round a body: tubes, sheets and caps whose shape comes from what lies under them."""

from folk import *
from mathutils.bvhtree import BVHTree

rng = np.random.default_rng(7)


# ------------------------------------------------------------------ posing (arrays only)
def turn_between(a, b):
    a = a / np.linalg.norm(a)
    b = b / np.linalg.norm(b)
    v = np.cross(a, b)
    c = a @ b
    K = np.array([[0, -v[2], v[1]], [v[2], 0, -v[0]], [-v[1], v[0], 0]])
    return np.eye(3) + K + K @ K / (1 + c) if c > -0.9999 else -np.eye(3)


def spin(axis, deg):
    a = np.asarray(axis, float)
    a /= np.linalg.norm(a)
    t = math.radians(deg)
    K = np.array([[0, -a[2], a[1]], [a[2], 0, -a[0]], [-a[1], a[0], 0]])
    return np.eye(3) + math.sin(t) * K + (1 - math.cos(t)) * K @ K


def matrices(r, dirs, hips=None):
    """dirs: bone -> (next bone, direction it is to point in) or a 3x3 turn on top of its parent's. 4x4 for each bone, in the world."""
    out = {}
    for b in r.bones:
        p = r.parent[b]
        M = out[p] if p else np.eye(4)
        if p is None and hips is not None:
            M = M.copy()
            M[:3, 3] += hips
        d = dirs.get(b)
        if d is not None:
            R = d if isinstance(d, np.ndarray) else turn_between(M[:3, :3] @ (r.head[d[0]] - r.head[b]), np.asarray(d[1], float))
            j = M @ np.array([*r.head[b], 1])
            A = np.eye(4)
            A[:3, :3] = R
            A[:3, 3] = j[:3] - R @ j[:3]
            M = A @ M
        out[b] = M
    return np.array([out[b] for b in r.bones])


def posed(p, M, back=False):
    T = np.einsum("vb,bij->vij", p.W, M)
    if back:
        T = np.linalg.inv(T)
    q = p.copy()
    q.V = np.einsum("vij,vj->vi", T[:, :3, :3], p.V) + T[:, :3, 3]
    t = T[p.F][:, :, :3, :3]
    q.N = np.einsum("fkij,fkj->fki", t, p.N)
    q.N /= np.maximum(np.linalg.norm(q.N, axis=2, keepdims=True), 1e-9)
    return q


def at_ease(r, out=0.22):
    d = {}
    for s, x in (("l", 1), ("r", -1)):
        d["upper_arm_" + s] = ("lower_arm_" + s, (x * out, 0.02, -1))
        d["lower_arm_" + s] = ("hand_" + s, (x * out * 0.5, -0.10, -1))
    return matrices(r, d)


# ------------------------------------------------------------------ what lies under them
class Under:
    def __init__(s, *parts):
        p = join(*parts) if len(parts) > 1 else parts[0]
        s.p = p
        s.tree = BVHTree.FromPolygons(p.V.tolist(), p.F.tolist())

    def out(s, c, d, far=1.2):
        """how far the surface reaches from c along d (0: not there)"""
        h = s.tree.ray_cast(Vector(c + np.asarray(d) * far), Vector(-np.asarray(d)), far)
        return far - h[3] if h[0] is not None else 0.0

    def weights(s, V, rounds=0):
        F = s.p.F
        W = np.empty((len(V), s.p.W.shape[1]))
        for i, v in enumerate(V):
            q, _, f, _ = s.tree.find_nearest(Vector(v))
            t = s.p.V[F[f]]
            q = np.array(q)
            m = np.stack([t[1] - t[0], t[2] - t[0]], 1)
            b = np.linalg.lstsq(m, q - t[0], rcond=None)[0]
            b = np.clip([1 - b.sum(), *b], 0, 1)
            W[i] = (s.p.W[F[f]] * (b / b.sum())[:, None]).sum(0)
        return W

    def clear(s, V, gap, only=None):
        """pushes points out until they are gap away from it"""
        V = V.copy()
        for _ in range(2):
            for i, v in enumerate(V):
                q, n, f, d = s.tree.find_nearest(Vector(v), gap * 4 + 0.05)
                if q is None:
                    continue
                q = np.array(q)
                n = np.array(n)
                side = (v - q) @ n
                if side < gap * 0.9:
                    V[i] = q + n * gap if side < 0 or d < 1e-5 else q + (v - q) / max(d, 1e-6) * gap if d < gap else v
        return V


def around(a, k=2):
    return sum(np.roll(a, i, -1) for i in range(-k, k + 1)) / (2 * k + 1)


def taut(r, th):
    """what a cloth pulled round these radii (at the angles th, all the way round) would do: their convex hull"""
    x, y = r * np.sin(th), -r * np.cos(th)
    P = np.c_[x, y]
    n = len(P)
    best = r.copy()
    from scipy.spatial import ConvexHull

    ok = r > 1e-4
    if ok.sum() < 4:
        return r
    h = ConvexHull(P[ok])
    E = h.equations  # a x + b y + c = 0, outside > 0
    d = np.c_[np.sin(th), -np.cos(th)]
    den = d @ E[:, :2].T
    t = np.where(den > 1e-9, -E[:, 2] / np.where(den > 1e-9, den, 1), 1e9)
    return t.min(1)


# ------------------------------------------------------------------ sheets
def grid(X, closed, uv, rig, pic, flip=False):
    """X rows x cols x 3 -> Part (weights still to come); uv rows x cols(+1 if closed) x 2"""
    r, c = X.shape[:2]
    idx = np.arange(r * c).reshape(r, c)
    C = c if closed else c - 1
    F = []
    T = []
    for i in range(r - 1):
        for j in range(C):
            k = (j + 1) % c
            a, b, d, e = idx[i, j], idx[i, k], idx[i + 1, j], idx[i + 1, k]
            ua, ub, ud, ue = uv[i, j], uv[i, j + 1], uv[i + 1, j], uv[i + 1, j + 1]
            F += [(a, d, b), (b, d, e)]
            T += [(ua, ud, ub), (ub, ud, ue)]
    F = np.array(F)
    T = np.array(T, float)
    if flip:
        F = F[:, ::-1]
        T = T[:, ::-1]
    p = Part(X.reshape(-1, 3).astype(float), F, T, np.zeros((len(F), 3, 3)), np.zeros((r * c, len(rig.bones))), np.full(len(F), pic))
    p.N = smooth_normals(p, 6)
    return p


def metric(X, closed, tile=1.0):
    """UVs in metres along the sheet, so that a weave is as fine everywhere"""
    Y = np.concatenate([X, X[:, :1]], 1) if closed else X
    across = np.linalg.norm(np.diff(Y, axis=1), axis=2).max(0)
    u = np.r_[0, np.cumsum(across)]
    down = np.linalg.norm(np.diff(Y, axis=0), axis=2).mean(1)
    v = -np.r_[0, np.cumsum(down)]
    return np.stack(np.broadcast_arrays(u[None], v[:, None]), -1) / tile


def lined(p, thick=0.004):
    """a sheet seen from both sides: the same again, turned round and a little further in"""
    q = p.copy()
    n = np.zeros_like(p.V)
    np.add.at(n, p.F.ravel(), p.N.reshape(-1, 3))
    n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)
    q.V = p.V - n * thick
    q.F = p.F[:, ::-1]
    q.UV = p.UV[:, ::-1]
    q.N = -p.N[:, ::-1]
    return join(p, q)


def folds(th, seed, ks=(5, 8, 13, 17), sharp=1.5):
    g = np.random.default_rng(seed)
    f = sum(g.uniform(0.6, 1) * np.cos(k * th + g.uniform(0, 6.28) + 0.4 * np.sin(2 * th + g.uniform(0, 6.28))) for k in ks) / len(ks) ** 0.5
    f = (f - f.min()) / np.ptp(f)
    return 1 - (1 - f) ** sharp  # broad ridges, narrow valleys


def smoothstep(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def tube(
    under,
    rig,
    c,
    zs,
    th,
    ease,
    hang_from=None,
    flare=0.0,
    fold=0.0,
    seed=1,
    pic=0,
    closed=True,
    tight=True,
    cycle=None,
    ks=(5, 8, 13, 17),
    drop=None,
    lift=None,
):
    """cloth round the body at the heights zs (from the top) and angles th; c(z): the middle. Below hang_from it hangs straight down from the widest place."""
    full = np.linspace(-np.pi, np.pi, 96, endpoint=False)
    R = []
    for z in zs:
        m = c(z)
        r = np.array([under.out(np.array([m[0], m[1], z]), (math.sin(t), -math.cos(t), 0)) for t in full])
        R.append(taut(r, full) if tight else around(r, 2))
    R = np.array(R)
    if hang_from is not None:
        for i in range(1, len(zs)):
            if zs[i] < hang_from:
                R[i] = np.maximum(R[i], R[i - 1])
    for i in range(2):
        R[1:-1] = np.maximum(R[1:-1], (R[:-2] + 2 * R[1:-1] + R[2:]) / 4)
    X = np.empty((len(zs), len(th), 3))
    f = folds(full, seed, ks)
    top = zs[0] if hang_from is None else hang_from
    depth = max(1e-6, top - zs[-1])
    for i, z in enumerate(zs):
        t = np.clip((top - z) / depth, 0, 1)
        r = R[i] + (ease[i] if hasattr(ease, "__len__") else ease) + flare * t**1.1 + fold * t**0.5 * (f - 0.25)
        q = np.interp(th, np.r_[full, np.pi], np.r_[r, r[0]], period=None)
        m = c(z)
        zz = z + (drop(th) if drop is not None else 0) * t
        X[i] = np.stack([m[0] + q * np.sin(th), m[1] - q * np.cos(th), np.broadcast_to(zz, th.shape)], -1)
    return X


def skirt_weights(p, rig, knee, top):
    """hips above, thighs and shins further down, one side going over into the other"""
    x, z = p.V[:, 0], p.V[:, 2]
    L = smoothstep(-0.10, 0.10, x)
    leg = smoothstep(top, top - 0.35, z) * 0.8
    low = smoothstep(knee + 0.12, knee - 0.25, z) * 0.45
    W = np.zeros((len(x), len(rig.bones)))
    k = rig.col
    W[:, k["hips"]] = 1 - leg
    for s, q in (("l", L), ("r", 1 - L)):
        W[:, k["upper_leg_" + s]] = leg * q * (1 - low)
        W[:, k["lower_leg_" + s]] = leg * q * low
    p.W = W
    return p
