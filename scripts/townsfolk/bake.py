"""Makes the townspeople: Models/Characters/Townsfolk/<Name>/, an FBX and three pictures each.

    pip install bpy numpy scipy pillow
    git lfs pull                      # their bodies and heads come from models in this repository
    python3 bake.py                   # all fifteen, a little over a minute each
    python3 bake.py Weaver Smith      # only these; OUT=folder writes them somewhere else

figures.py says what each of them wears. The clothes are drawn round the body (wear, garb, women, men, outfits,
north), their cloth is painted by cloth.py, the faces of the women are changed by visage.py, and this file
takes away what is covered, packs everything into one picture and writes it. Seeds are fixed: the same comes out
every time. tools.py makes what they hold at their work.
"""

import figures
from figures import *
from scipy.ndimage import gaussian_filter, map_coordinates
import os, time

SIZE = 2048
FURS = {PIC["tuft"]}
STRIP = 0.15
COVER = 0.2  # smoothness is kept as COVER+(1-COVER)*s; below half of COVER there is nothing


def islands(p):
    """faces that share an edge both in space and in the picture"""
    at = weld(p)
    k = np.concatenate([at[p.F][..., None], np.round(p.UV * 8192).astype(int), np.broadcast_to(p.P[:, None, None], (len(p.F), 3, 1))], -1).reshape(
        -1, 4
    )
    _, c = np.unique(k, axis=0, return_inverse=True)
    c = c.reshape(-1, 3)
    n = c.max() + 1
    root = np.arange(n)
    e = np.concatenate([c[:, [0, 1]], c[:, [1, 2]]])
    while True:
        lo = np.minimum(root[e[:, 0]], root[e[:, 1]])
        new = root.copy()
        np.minimum.at(new, e[:, 0], lo)
        np.minimum.at(new, e[:, 1], lo)
        new = new[new]
        if (new == root).all():
            break
        root = new
    return np.unique(root[c[:, 0]], return_inverse=True)[1]


def occlusion(p, rays=24, far=0.6, seed=0):
    """how much of the sky each point sees, close things counting more; and whether it is buried"""
    t = BVHTree.FromPolygons(p.V.tolist(), p.F.tolist())
    g = np.random.default_rng(seed)
    n = vertex_normals(p)
    at = weld(p)
    _, first = np.unique(at, return_index=True)
    d = g.normal(size=(rays, 3))
    d /= np.linalg.norm(d, axis=1, keepdims=True)
    o = np.ones(len(p.V))
    out = np.zeros(len(p.V), bool)
    key = np.unique(np.c_[at, np.round(n * 3).astype(int)], axis=0, return_index=True, return_inverse=True)
    idx, inv = key[1], np.ravel(key[2])
    oc = np.empty(len(idx))
    see = np.empty(len(idx), bool)
    for j, i in enumerate(idx):
        v = Vector(p.V[i] + n[i] * 0.0025)
        q = np.where((d @ n[i])[:, None] < 0, -d, d)
        s = 0
        w = 0
        free = 0
        for k in range(rays):
            c = q[k] @ n[i]
            h = t.ray_cast(v, Vector(q[k]), far)
            w += c
            if h[0] is None:
                s += c
                free += 1
            else:
                s += c * min(1, h[3] / far) ** 0.6
        oc[j] = s / w
        see[j] = free > 0
    return oc[inv], see[inv]


def shown(p, ask, rays=24, far=0.6):
    """faces whose corners all lie buried but whose middle can be seen"""
    t = BVHTree.FromPolygons(p.V.tolist(), p.F.tolist())
    g = np.random.default_rng(5)
    d = g.normal(size=(rays, 3))
    d /= np.linalg.norm(d, axis=1, keepdims=True)
    n = p.N.mean(1)
    c = p.centres()
    out = np.zeros(len(p.F), bool)
    for i in np.flatnonzero(ask):
        v = Vector(c[i] + n[i] * 0.0025)
        q = np.where((d @ n[i])[:, None] < 0, -d, d)
        out[i] = any(t.ray_cast(v, Vector(q[k]), far)[0] is None for k in range(rays))
    return out


def pack(p, weight):
    """new places in one square for every island, all to the same measure times weight; furs go to a tile of their own"""
    isl = islands(p)
    fur = np.isin(p.P, list(FURS))
    t = p.V[p.F]
    A3 = np.linalg.norm(np.cross(t[:, 1] - t[:, 0], t[:, 2] - t[:, 0]), axis=1)
    e = p.UV
    a = e[:, 1] - e[:, 0]
    b = e[:, 2] - e[:, 0]
    A2 = np.abs(a[:, 0] * b[:, 1] - a[:, 1] * b[:, 0])
    s3 = np.bincount(isl, A3 * weight**2) / np.maximum(np.bincount(isl, A2), 1e-12)
    U = p.UV * np.sqrt(np.clip(s3, 1e-8, None))[isl][:, None, None]
    keep = ~fur
    q = p.keep(keep)
    me = bpy.data.meshes.new("pack")
    me.vertices.add(keep.sum() * 3)
    n = keep.sum()
    me.vertices.foreach_set("co", np.c_[U[keep].reshape(-1, 2), np.repeat(isl[keep], 3) * 1.0].ravel())
    # points are joined again inside an island, so that Blender sees it as one
    c = np.round(np.c_[U[keep].reshape(-1, 2) * 1e4, np.repeat(isl[keep], 3)]).astype(int)
    _, f, inv = np.unique(c, axis=0, return_index=True, return_inverse=True)
    inv = np.ravel(inv)
    bpy.data.meshes.remove(me)
    me = bpy.data.meshes.new("pack")
    P = np.c_[U[keep].reshape(-1, 2), np.repeat(isl[keep], 3) * 1.0][f]
    tri = inv.reshape(-1, 3)
    good = (tri[:, 0] != tri[:, 1]) & (tri[:, 1] != tri[:, 2]) & (tri[:, 0] != tri[:, 2])
    _, un = np.unique(np.sort(tri, 1), axis=0, return_index=True)
    once = np.zeros(len(tri), bool)
    once[un] = True
    good &= once
    me.from_pydata(P.tolist(), [], tri[good].tolist())
    l = me.uv_layers.new()
    lv = np.empty(len(me.loops), int)
    me.loops.foreach_get("vertex_index", lv)
    l.data.foreach_set("uv", P[lv, :2].ravel())
    o = bpy.data.objects.new("pack", me)
    bpy.context.scene.collection.objects.link(o)
    for x in bpy.context.selected_objects:
        x.select_set(False)
    o.select_set(True)
    bpy.context.view_layer.objects.active = o
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.pack_islands(rotate=False, scale=True, margin_method="FRACTION", margin=0.0016, shape_method="AABB")
    bpy.ops.object.mode_set(mode="OBJECT")
    uv = np.empty(len(me.loops) * 2)
    me.uv_layers.active.data.foreach_get("uv", uv)
    uv = uv.reshape(-1, 2)
    W = np.zeros((len(p.F), 3, 2))
    N_ = np.full((len(tri), 3, 2), np.nan)
    N_[good] = uv.reshape(-1, 3, 2)
    isk = isl[keep]
    mid = np.zeros((isk.max() + 1, 2))
    cn = np.zeros(isk.max() + 1)
    np.add.at(mid, isk[good], N_[good].mean(1))
    np.add.at(cn, isk[good], 1)
    mid /= np.maximum(cn, 1)[:, None]
    N_[~good] = mid[isk[~good]][:, None]
    W[keep] = N_
    assert (lv.reshape(-1, 3) == tri[good]).all()
    bpy.data.objects.remove(o)
    hi = W[keep].reshape(-1, 2).max(0)
    strip = STRIP if fur.any() else 0
    scale = min(1 / hi[0], (1 - strip) / hi[1]) * 0.999
    W[keep] *= scale
    return W, fur, strip


def sample(im, u, v):
    h, w = im.shape[:2]
    x = (u % 1) * w - 0.5
    y = (1 - v % 1) * h - 0.5
    x0 = np.floor(x).astype(int)
    y0 = np.floor(y).astype(int)
    fx = (x - x0)[:, None]
    fy = (y - y0)[:, None]
    g = lambda a, b: im[b % h, a % w]
    return (g(x0, y0) * (1 - fx) + g(x0 + 1, y0) * fx) * (1 - fy) + (g(x0, y0 + 1) * (1 - fx) + g(x0 + 1, y0 + 1) * fx) * fy


def smaller(a, k):
    """a picture halved k times"""
    for _ in range(k):
        a = half(a)
    return a


_vol = {}


def noise3(P, cell, seed):
    """a cloud of noise in space, about cell metres from one lump to the next"""
    if seed not in _vol:
        v = gaussian_filter(np.random.default_rng(seed).normal(size=(48,) * 3), 1.6, mode="wrap")
        _vol[seed] = (v / v.std()).astype(np.float32)
    return map_coordinates(_vol[seed], [P[..., i].ravel() / cell * 3.2 for i in range(3)], order=1, mode="grid-wrap").reshape(P.shape[:-1])


def paint(p, W, pc, extra, size, mask=None):
    """fills the picture triangle by triangle; extra: values at the points to be carried along"""
    base = np.zeros((size, size, 4), np.float32)
    nor = np.zeros((size, size, 4), np.float32)
    nor[...] = (0.5, 0.5, 1, 1)
    ex = np.zeros((size, size, extra.shape[1]), np.float32)
    src = np.full((size, size), -1, np.int32)
    T = W * size
    T[..., 1] = size - T[..., 1]
    lo = np.floor(T.min(1) - 0.5).astype(int).clip(0, size - 1)
    hi = np.ceil(T.max(1) + 0.5).astype(int).clip(0, size - 1)
    buf = {}
    for i in range(len(T)):
        if mask is not None and not mask[i]:
            continue
        a, b, c = T[i]
        d = (b[0] - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (b[1] - a[1])
        if abs(d) < 1e-9:
            continue
        x, y = np.meshgrid(np.arange(lo[i, 0], hi[i, 0] + 1) + 0.5, np.arange(lo[i, 1], hi[i, 1] + 1) + 0.5)
        w1 = ((x - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (y - a[1])) / d
        w2 = ((b[0] - a[0]) * (y - a[1]) - (x - a[0]) * (b[1] - a[1])) / d
        w0 = 1 - w1 - w2
        e = 1.2 / max(1, math.sqrt(abs(d)))
        m = (w0 >= -e) & (w1 >= -e) & (w2 >= -e)
        if not m.any():
            continue
        X = (x[m] - 0.5).astype(int)
        Y = (y[m] - 0.5).astype(int)
        w = np.stack([w0[m], w1[m], w2[m]], 1)
        inside = (w >= 0).all(1)
        free = (src[Y, X] < 0) | inside
        X, Y, w = X[free], Y[free], w[free]
        w = np.clip(w, 0, 1)
        w /= w.sum(1, keepdims=True)
        buf.setdefault(int(p.P[i]), []).append((X, Y, w @ p.UV[i], np.full(len(X), i)))
        src[Y, X] = i
        ex[Y, X] = w @ extra[p.F[i]]
    for k, v in buf.items():
        X = np.concatenate([q[0] for q in v])
        Y = np.concatenate([q[1] for q in v])
        uv = np.concatenate([q[2] for q in v])
        i = np.concatenate([q[3] for q in v])
        ok = src[Y, X] == i
        X, Y, uv = X[ok], Y[ok], uv[ok]
        a = pc[k]
        t = p.P == k
        area = (
            lambda q: np.abs((q[:, 1, 0] - q[:, 0, 0]) * (q[:, 2, 1] - q[:, 0, 1]) - (q[:, 1, 1] - q[:, 0, 1]) * (q[:, 2, 0] - q[:, 0, 0])).sum() / 2
        )
        pic0 = a[0] if isinstance(a, list) else a
        level = int(np.clip(round(math.log2(max(1e-6, pic0.shape[0] / size * math.sqrt(area(p.UV[t]) / max(area(W[t]), 1e-12))))), 0, 4))
        if level:
            a = [smaller(x, level) for x in a] if isinstance(a, list) else smaller(a, level)
        base[Y, X] = sample(a[0] if isinstance(a, list) else a, uv[:, 0], uv[:, 1])
        n = a[1] if isinstance(a, list) else _own_normal.get(k)
        if n is not None:
            nor[Y, X] = sample(n, uv[:, 0], uv[:, 1])
    return base, nor, ex, src


_own_normal = {}


def spread(a, used, steps=(2, 6, 18)):
    used = used.astype(np.float32)
    for r in steps:
        b = gaussian_filter(a * used[..., None], (r, r, 0))
        w = gaussian_filter(used, r)
        a = np.where(used[..., None] > 0, a, np.where(w[..., None] > 1e-3, b / np.maximum(w[..., None], 1e-6), a))
        used = np.maximum(used, (w > 1e-3).astype(np.float32))
    return a


def half(a):
    return (a[::2, ::2] + a[1::2, ::2] + a[::2, 1::2] + a[1::2, 1::2]) / 4


SMOOTH = dict(
    hide=0.14,
    quilt=0.36,
    wool=0.10,
    linen=0.14,
    homespun=0.10,
    leather=0.34,
    fur=0.12,
    tuft=0.10,
    felt=0.08,
    hair=0.34,
    straw=0.18,
    bead=0.72,
    bronze=0.62,
    wood=0.25,
    steel=0.6,
)
WEIGHT = dict(
    tuft=0.6,
    hide=0.62,
    quilt=0.7,
    wool=0.62,
    linen=0.62,
    homespun=0.6,
    leather=0.75,
    fur=0.62,
    felt=0.7,
    hair=1.0,
    straw=0.8,
    bead=0.8,
    bronze=1.0,
    wood=0.7,
    steel=0.7,
)


def hair_of(name, base, pos, H, own):
    """which points of somebody's own picture are hair, from their colour and where they are on the head"""
    c = base[..., :3]
    l = c.max(2)
    sat = (l - c.min(2)) / np.maximum(l, 0.05)
    d = pos - H
    eye = np.minimum(np.linalg.norm(d - np.array([0.032, -0.085, -0.030]), axis=2), np.linalg.norm(d - np.array([-0.032, -0.085, -0.030]), axis=2))
    lim = {
        "NordicWarrior": (0.74, 0.64),
        "RomanStatesman": (0.36, 0.26),
        "VikingSoldierA": (0.44, 0.34),
        "Bandit": (0.34, 0.24),
        "VillagerMan": (0.30, 0.18),
        "VillagerWoman": (0.34, 0.22),
    }.get(name, (0.4, 0.3))
    m = 1 - smoothstep(lim[1], lim[0], l)
    return m * smoothstep(0.013, 0.022, eye) * own * smoothstep(-0.21, -0.19, d[..., 2])


def stances(p, M, rig):
    """as the clothes were made, arms at the sides; arms out; and arms up before the chest: what one hides another shows"""
    rest = posed(p, M, back=True)
    d = {}
    for s, x in (("l", 1), ("r", -1)):
        d["upper_arm_" + s] = ("lower_arm_" + s, (x * 0.35, -0.75, -0.45))
        d["lower_arm_" + s] = ("hand_" + s, (-x * 0.15, -1, 0.35))
    return [p, rest, posed(rest, matrices(rig, d))]


def make(name, out=None, size=SIZE, show_it=False):
    t0 = time.time()
    w, pic, D = F[name]()
    m = w.m
    rig = m.rig
    p = join(*w.all)
    man = isinstance(m, Man)
    whose = getattr(m, "whose", None) if man else "VillagerWoman"
    if man:  # the hairs of his beard are drawn on cards, which nothing else here needs
        c = p.UV.mean(1) % 1
        p = p.keep(~((p.P == (1 if whose == "VillagerMan" else -5)) & (c[:, 0] > 0.5) & (c[:, 1] > 0.25) & (c[:, 1] < 0.5)))
    else:
        c = p.UV.mean(1) % 1
        p = p.keep(~((p.P == 0) & (c[:, 0] > 0.248) & (c[:, 0] < 0.306) & (c[:, 1] > 0.645) & (c[:, 1] < 0.705)))
    n0 = len(p.F)
    keep = np.zeros(n0, bool)
    skies = []
    for q in stances(p, m.M, rig):
        ao, see = occlusion(q)
        k_ = see[q.F].any(1)
        keep |= k_ | shown(q, ~k_)
        skies.append(ao)
    p = p.keep(keep)
    u = np.unique(np.arange(len(keep))[keep])
    ao = np.maximum(*[occlusion(q, 18, seed=1)[0] for q in stances(p, m.M, rig)[:2]])
    pc = pics(None)
    pc[0] = m.pic
    pc[1] = pic if man else m.pic
    _own_normal.clear()
    _own_normal[0] = picture(rig.name, "Normal")
    if man:
        _own_normal[1] = picture(whose, "Normal")
    if w.fur:
        q = pc[PIC["fur"]]
        q = [q[0].copy(), q[1]]
        q[0][..., :3] = np.clip(q[0][..., :3] * np.array(w.fur) / np.array((0.50, 0.395, 0.295)) * 0.66, 0, 1)
        pc[PIC["fur"]] = q
    wt = np.ones(len(p.F))
    z = p.centres()[:, 2]
    for k, i in PIC.items():
        wt[p.P == i] = WEIGHT.get(k, 0.6)
    own = p.P < 2
    wt[own & (z > m.H[2] - 0.24)] = 1.9
    wt[own & (z < m.H[2] - 0.24)] = 0.75
    W, tuft, strip = pack(p, wt)
    ex = np.c_[p.V, ao]
    base, nor, e, src = paint(p, W, pc, ex, size, ~tuft)
    used = src >= 0
    f = np.maximum(src, 0)
    PF = p.P[f]
    DF = p.D[f] * used
    mask = np.zeros((size, size, 4), np.float32)
    for ch, k in ((0, 3), (1, 1), (2, 2)):
        mask[..., ch] = (DF == k) * used
    sm = np.full(size * size, 0.30, np.float32).reshape(size, size)
    for k, i in PIC.items():
        sm[used & (PF == i)] = SMOOTH[k]
    mask[..., 3] = COVER + (1 - COVER) * sm
    pos = e[..., :3]
    h = hair_of(whose, base, pos, m.H, (PF < 2) & used)
    if whose == "NordicWarrior":
        d_ = pos - m.H
        h = np.maximum(h, smoothstep(0.0, 0.015, d_[..., 2] - 0.024 + 1.2 * np.clip(d_[..., 1] + 0.075, 0, 0.05)) * ((PF < 2) & used))
    mask[..., 0] = np.maximum(mask[..., 0], h)
    # what can be dyed has no colour of its own; hair keeps its light and dark
    g = base[..., :3].mean(2)
    b = gaussian_filter(g * h, 18) / np.maximum(gaussian_filter(h, 18), 1e-3)
    un = np.clip(g / np.maximum(b, 0.02), 0.5, 1.45) ** (0.55 if whose == "NordicWarrior" else 0.9) * 0.56
    base[..., :3] = base[..., :3] * (1 - h[..., None]) + (un[..., None] * np.array([1, 0.97, 0.94])) * h[..., None]
    # worn: faded where it has lumps to rub, darker in the hollows, stained and muddy towards the ground
    sky = np.clip(e[..., 3], 0, 1)
    z = pos[..., 2]
    stuffs = (np.isin(PF, [PIC[k] for k in ("wool", "linen", "homespun", "felt", "leather", "hide", "quilt")]) & used)[..., None]
    far = noise3(pos, 0.16, 1)
    mid = noise3(pos, 0.05, 2)
    fine = noise3(pos, 0.018, 3)
    wear = 1 + 0.055 * far + 0.035 * mid
    wear *= 1 - 0.16 * smoothstep(0.9, 1.9, noise3(pos, 0.09, 4))
    wear *= 1 + 0.10 * smoothstep(0.72, 0.95, sky) * smoothstep(-0.2, 1.2, mid + fine * 0.6)
    mud = np.clip(smoothstep(0.42, 0.04, z + 0.07 * far + 0.035 * mid) * np.clip(0.75 + 0.35 * fine, 0.2, 1.2), 0, 1)[..., None] * 0.55
    base[..., :3] = np.where(stuffs, base[..., :3] * wear[..., None] * (1 - mud * np.array((0.42, 0.50, 0.60))), base[..., :3] * (1 - mud * 0.6))
    base[..., :3] *= (0.46 + 0.54 * sky**0.8)[..., None]
    if tuft.any():
        h_ = size - int(round((1 - strip) * size))
        base[:h_], nor[:h_], cv = cloth.cards(size, h_, tint=w.fur, curl=w.curl)
        mask[:h_] = 0
        mask[:h_, :, 3] = cv * (COVER + (1 - COVER) * SMOOTH["tuft"])
        used[:h_] = True
        mask[:h_, size // 2 :, 0] = 1
        i = np.flatnonzero(tuft)
        U = p.UV[i]
        W[i, :, 0] = U[..., 0]
        W[i, :, 1] = 1 - strip + U[..., 1] * strip
    base = half(spread(base, used)) if size > SIZE else spread(base, used)
    nor = half(spread(nor, used))
    mask = half(spread(mask, used))
    q = nor[..., :3] * 2 - 1
    q /= np.maximum(np.linalg.norm(q, axis=2, keepdims=True), 1e-6)
    nor[..., :3] = q * 0.5 + 0.5
    r = Part(p.V, p.F, W, p.N, p.W, p.P, p.D)
    print("@@", name, n0, "->", len(p.F), "faces", len(p.V), "points", round(time.time() - t0, 1), "s", "tufts", int(tuft.sum()))
    return dict(name=name, rig=rig, m=m, part=r, base=base, nor=nor, mask=mask, dyes=D, man=man)


def dress(o, dyes=None, skin=(1, 1, 1)):
    """the shader's sum, for a look at it"""
    d = dyes or o["dyes"]
    b = o["base"][..., :3].copy()
    M = np.repeat(np.repeat(o["mask"], 2, 0), 2, 1) if o["mask"].shape[0] < b.shape[0] else o["mask"]
    for ch, k in ((0, 3), (1, 1), (2, 2)):
        b *= 1 + M[..., ch : ch + 1] * (np.array(d.get(k, (1, 1, 1)), np.float32) - 1)
    return np.clip(np.dstack([b, np.ones(b.shape[:2])]), 0, 1).astype(np.float32)


def write(o, folder):
    """the FBX with the skeleton it had, and its three pictures"""
    from PIL import Image

    n = o["name"]
    rig = o["rig"]
    p = o["part"]
    d = pathlib.Path(folder) / n
    d.mkdir(parents=True, exist_ok=True)
    q = posed(p, o["m"].M, back=True)
    old = rig.obj
    mw = np.linalg.inv(np.array(old.matrix_world))
    V = q.V @ mw[:3, :3].T + mw[:3, 3]
    N = q.N @ np.array(old.matrix_world)[:3, :3]
    N /= np.maximum(np.linalg.norm(N, axis=2, keepdims=True), 1e-9)
    # a point for every place and bone share; the corners keep their own normals and places in the picture
    me = bpy.data.meshes.new(old.data.name)
    me.from_pydata(V.tolist(), [], p.F.tolist())
    assert len(me.polygons) == len(p.F)
    l = me.uv_layers.new(name="UVMap")
    l.data.foreach_set("uv", p.UV.astype(np.float32).ravel())
    me.polygons.foreach_set("use_smooth", np.ones(len(p.F), bool))
    me.normals_split_custom_set(N.reshape(-1, 3).tolist())
    was = old.data
    names = [g.name for g in old.vertex_groups]
    old.data = me
    old.vertex_groups.clear()
    gs = [old.vertex_groups.new(name=b) for b in rig.bones]
    W = p.W.copy()
    cut = np.sort(W, 1)[:, -4][:, None]
    W[W < np.maximum(cut, 0.01)] = 0
    W /= W.sum(1, keepdims=True)
    for b in np.flatnonzero(W.any(0)):
        w = np.round(W[:, b], 3)
        for x in np.unique(w[w > 0]):
            gs[b].add(np.flatnonzero(w == x).tolist(), float(x), "REPLACE")
    for g in list(old.vertex_groups):
        if not W[:, rig.col[g.name]].any():
            old.vertex_groups.remove(g)
    me.materials.clear()
    for x in bpy.context.scene.collection.all_objects:
        x.select_set(False)
    for x in (old, rig.arm):
        x.hide_set(False)
        x.select_set(True)
    bpy.context.view_layer.objects.active = rig.arm
    bpy.ops.export_scene.fbx(
        filepath=str(d / f"{n}.fbx"),
        use_selection=True,
        object_types={"ARMATURE", "MESH"},
        add_leaf_bones=False,
        bake_anim=False,
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z",
        axis_up="Y",
        path_mode="STRIP",
        embed_textures=False,
        mesh_smooth_type="FACE",
        use_armature_deform_only=False,
        primary_bone_axis="Y",
        secondary_bone_axis="X",
    )
    im = lambda a: Image.fromarray((np.clip(a, 0, 1) * 255 + 0.5).astype(np.uint8))
    im(o["base"][..., :3]).save(d / f"{n}_BaseColor.jpg", quality=90, subsampling=0)
    im(half(o["nor"])[..., :3] if o["nor"].shape[0] > 1024 else o["nor"][..., :3]).save(d / f"{n}_Normal.png", optimize=True)
    k = half(o["mask"]) if o["mask"].shape[0] > 1024 else o["mask"]
    im(k).save(d / f"{n}_Mask.png", optimize=True)


if __name__ == "__main__":
    out = pathlib.Path(os.environ.get("OUT", CH / "Townsfolk"))
    for n in sys.argv[1:] or list(figures.F):
        bpy.ops.wm.read_factory_settings(use_empty=True)
        figures._M.clear()
        write(make(n), out)
