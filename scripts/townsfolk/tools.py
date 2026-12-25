"""python3 tools.py : what the townspeople hold at their work, as one FBX with one picture. The grip is at the
origin and the far end up (+Z here, +Y in Unity); an edge looks along -Y (+Z in Unity)."""

import sys, math, pathlib
import bpy, numpy as np
from mathutils import Vector
from PIL import Image

A = pathlib.Path(__file__).resolve().parents[2] / "medival_combat/Assets/_Project"
P = A / "Textures"
out = A / "Models/Props/TownTools"
out.mkdir(parents=True, exist_ok=True)
g = np.random.default_rng(3)
C = 256


def tile(p, crop, tint=(1, 1, 1), turn=False, gain=1):
    a = Image.open(P / p).convert("RGB")
    w = a.width
    a = a.crop((0, 0, int(w * crop), int(w * crop))).resize((C, C), Image.LANCZOS)
    a = np.asarray(a, float) / 255
    if turn:
        a = np.rot90(a)
    return np.clip(((a - a.mean((0, 1))) * gain + a.mean((0, 1))) * np.array(tint), 0, 1)


def noise(n):
    a = np.asarray(Image.fromarray((g.random((n, n)) * 255).astype(np.uint8)).resize((C, C), Image.BICUBIC), float) / 255
    return a[..., None]


def wicker():
    y, x = np.mgrid[0:C, 0:C]
    r = y // 10
    s = ((x + (r % 2) * 13) % 26 - 13) / 13
    a = 0.45 + 0.55 * np.cos((y % 10 - 4.5) / 5 * 1.35) * (1 - 0.35 * s**2)
    return np.clip(np.array([0.62, 0.46, 0.28]) * a[..., None] * (0.8 + 0.4 * noise(40)), 0, 1)


iron = np.clip(np.array([0.23, 0.225, 0.22]) * (0.75 + 0.35 * noise(24) + 0.25 * noise(90)), 0, 1)
bread = np.clip(np.array([0.62, 0.40, 0.20]) * (0.75 + 0.5 * noise(9)), 0, 1)
greens = np.clip(np.array([0.34, 0.40, 0.16]) * (0.6 + 0.8 * noise(20)), 0, 1)
T = [
    tile("MedievalTown/Wood/T_Wood_BaseColor.jpg", 0.5, (1.1, 1.0, 0.85)),
    wicker(),
    iron,
    tile("MedievalTown/Thatch/T_Thatch_BaseColor.jpg", 0.3, (0.95, 0.85, 0.7), gain=1.3),
    tile("Colosseum/Linen/T_Linen_BaseColor.jpg", 1, (0.80, 0.68, 0.50)),
    bread,
    greens,
    np.clip(np.array([0.72, 0.72, 0.70]) * (0.8 + 0.3 * noise(60)), 0, 1),
]
WOOD, WICKER, IRON, STRAW, SACK, BREAD, GREENS, STEEL = range(8)
sheet = np.vstack([np.hstack(T[:4]), np.hstack(T[4:])])
Image.fromarray((sheet * 255).astype(np.uint8)).save(out / "TownTools_BaseColor.jpg", quality=92, subsampling=0)


def cell(uv, k):
    uv = np.clip(np.asarray(uv, float) % 1.0001, 0.02, 0.98)
    return ((k % 4) + uv[0]) / 4, 1 - ((k // 4) + 1 - uv[1]) / 2


class Thing:
    def __init__(s, n):
        s.n = n
        s.V = []
        s.F = []
        s.U = []

    def grid(s, X, k, uv, close=True, ends=True):
        X = np.asarray(X, float)
        b = len(s.V)
        n, m = X.shape[:2]
        s.V += X.reshape(-1, 3).tolist()
        for i in range(n - 1):
            for j in range(m if close else m - 1):
                q = [(i, j), (i, (j + 1) % m), (i + 1, (j + 1) % m), (i + 1, j)]
                s.F.append([b + a * m + c for a, c in q])
                s.U.append([cell((min((c if (c or j < m - 1) else m) / m, 0.999) * uv[0], min(a / (n - 1), 0.999) * uv[1]), k) for a, c in q])
        if ends and close:
            for i, o in ((0, -1), (n - 1, 1)):
                f = [b + i * m + c for c in range(m)][::o]
                s.F.append(f)
                s.U.append([cell((0.5 + 0.4 * math.cos(c / m * 6.28), 0.5 + 0.4 * math.sin(c / m * 6.28)), k) for c in range(m)][::o])

    def tube(s, pts, r, k, m=8, uv=(0.3, 0.99), flat=1.0, **o):
        pts = np.asarray(pts, float)
        r = np.broadcast_to(r, len(pts))
        d = np.gradient(pts, axis=0)
        d /= np.linalg.norm(d, axis=1, keepdims=True)
        R = []
        for p, t, q in zip(pts, d, r):
            a = np.cross(t, (0, 1, 0) if abs(t[1]) < 0.9 else (1, 0, 0))
            a /= np.linalg.norm(a)
            b = np.cross(t, a)
            R.append([p + q * (math.cos(x) * a + math.sin(x) * b * flat) for x in np.arange(m) * 2 * math.pi / m])
        s.grid(R, k, uv, **o)

    def box(s, c, e, k, taper=(1, 1), axis=2, uv=(0.99, 0.99)):
        """taper: how much of its width and depth is left at the far end"""
        c = np.asarray(c, float)
        X = []
        for z, t in ((-1, (1, 1)), (1, taper)):
            X.append([c + np.array([x * e[0] * t[0], y * e[1] * t[1], z * e[2]]) / 2 for x, y in ((-1, -1), (1, -1), (1, 1), (-1, 1))])
        s.grid(X, k, uv)

    def prism(s, outline, w, edge, k):
        """a blade: its outline in y and z, its thickness, and which points are ground thin"""
        O = np.asarray(outline, float)
        X = [[(x * w / 2 * (0.12 if i in edge else 1), y, z) for i, (y, z) in enumerate(O)] for x in (-1, 1)]
        s.grid(np.array(X), k, (0.99, 0.99))

    def make(s):
        me = bpy.data.meshes.new(s.n)
        me.from_pydata(s.V, [], s.F)
        u = me.uv_layers.new(name="UVMap")
        i = 0
        for f in s.U:
            for c in f:
                u.data[i].uv = c
                i += 1
        o = bpy.data.objects.new(s.n, me)
        bpy.context.collection.objects.link(o)
        bpy.context.view_layer.objects.active = o
        o.select_set(True)
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_all(action="SELECT")
        bpy.ops.mesh.normals_make_consistent(inside=False)
        bpy.ops.mesh.quads_convert_to_tris()
        bpy.ops.object.mode_set(mode="OBJECT")
        bpy.ops.object.shade_auto_smooth(angle=math.radians(42)) if False else [setattr(p, "use_smooth", True) for p in me.polygons]
        me.set_sharp_from_angle(angle=math.radians(42))
        return o


def line(a, b, n=5):
    return np.linspace(a, b, n)


bpy.ops.wm.read_factory_settings(use_empty=True)
t = Thing("Axe")  # for one hand
t.tube([(0, 0, -0.10), (0, 0, 0), (0, -0.006, 0.14), (0, -0.003, 0.30), (0, 0.003, 0.445)], [0.018, 0.015, 0.014, 0.014, 0.016], WOOD, flat=1.3)
t.box((0, 0.003, 0.405), (0.030, 0.050, 0.062), IRON)
t.prism(
    [(-0.018, 0.377), (-0.018, 0.437), (-0.07, 0.444), (-0.118, 0.472), (-0.130, 0.405), (-0.118, 0.330), (-0.07, 0.372)], 0.026, (3, 4, 5), STEEL
)
axe = t
t = Thing("Hammer")
t.tube(line((0, 0, -0.09), (0, 0, 0.25)), [0.016, 0.015, 0.013, 0.013, 0.014], WOOD)
t.box((0, -0.010, 0.245), (0.040, 0.115, 0.044), IRON)
hammer = t
t = Thing("Broom")
t.tube(line((0, 0, -0.42), (0, 0, 0.78)), [0.014, 0.015, 0.014, 0.015, 0.016], WOOD)
t.tube(
    [(0, 0, 0.72), (0, 0, 0.78), (0, 0, 0.85), (0, 0, 1.0), (0, 0, 1.16)], [0.022, 0.036, 0.044, 0.072, 0.088], STRAW, m=12, uv=(0.99, 0.6), flat=0.75
)
t.tube([(0, 0, 0.775), (0, 0, 0.80)], [0.041, 0.043], SACK, m=12, flat=0.75)
broom = t
t = Thing("Fork")
t.tube(line((0, 0, -0.55), (0, 0, 0.80), 6), [0.014, 0.016, 0.015, 0.015, 0.016, 0.013], WOOD)
for x in (-1, 0, 1):
    t.tube(
        (
            [(0, 0, 0.74), (x * 0.06, 0, 0.80), (x * 0.105, -0.012, 0.90), (x * 0.10, -0.045, 1.10)]
            if x
            else [(0, 0, 0.78), (0, -0.004, 0.86), (0, -0.015, 0.96), (0, -0.045, 1.10)]
        ),
        [0.012, 0.012, 0.010, 0.004],
        WOOD,
        m=6,
    )
fork = t
t = Thing("Paddle")
t.tube(line((0, 0, -0.22), (0, 0, 0.42)), [0.013] * 5, WOOD)
t.box((0, 0, 0.52), (0.075, 0.016, 0.22), WOOD, taper=(0.9, 0.6))
paddle = t
t = Thing("Basket")
A = np.arange(20) * 2 * math.pi / 20
ring = lambda r, z, q=0: [(r * math.cos(a) * 1.12, r * math.sin(a), z) for a in A]
t.grid([ring(0.115, -0.17), ring(0.145, -0.12), ring(0.165, -0.04), ring(0.175, 0.03)], WICKER, (0.99, 0.8), ends=False)
t.grid([ring(0.110, -0.165), ring(0.160, 0.03)][::-1], WICKER, (0.99, 0.8), ends=False)
t.grid([ring(0.113, -0.168), ring(0.02, -0.169)], WICKER, (0.99, 0.3), ends=False)
t.tube(
    [(0.177 * math.cos(a) * 1.12, 0.177 * math.sin(a), 0.033) for a in np.linspace(0, 2 * math.pi, 21)],
    0.011,
    WICKER,
    m=6,
    uv=(0.3, 0.99),
    ends=False,
)
for x in (-1, 1):
    t.tube([(x * 0.19, -0.05, 0.03), (x * 0.213, -0.035, 0.055), (x * 0.215, 0.035, 0.055), (x * 0.19, 0.05, 0.03)], 0.008, WICKER, m=6)
for i, (x, y, z, r) in enumerate(
    [(-0.06, 0.03, 0.0, 0.062), (0.05, 0.05, 0.0, 0.058), (0.01, -0.06, 0.0, 0.060), (0.09, -0.03, 0.005, 0.045), (-0.09, -0.05, 0.005, 0.045)]
):
    k = BREAD if i < 3 else GREENS
    t.grid(
        [
            [
                (x + r * math.sin(p) * math.cos(a) * (1.35 if k == BREAD else 1), y + r * math.sin(p) * math.sin(a), z + r * 0.8 * math.cos(p))
                for a in np.arange(10) * 0.6283
            ]
            for p in (0.12, 0.6, 1.1, 1.6, 2.1)
        ][::-1],
        k,
        (0.99, 0.99),
    )
basket = t
t = Thing("Sack")
pts = line((0, 0, -0.02), (0, 0, 0.62), 9)
rr = np.array([0.035, 0.030, 0.075, 0.135, 0.17, 0.18, 0.165, 0.12, 0.04])
t.tube(pts, rr, SACK, m=14, uv=(0.99, 0.99), flat=0.8)
V = np.array(t.V)
a = np.arctan2(V[:, 1], V[:, 0])
V[:, :2] *= (1 + 0.05 * np.sin(3 * a + V[:, 2] * 9) + 0.03 * np.sin(7 * a - V[:, 2] * 20))[:, None]
t.V = V.tolist()
t.tube([(0, 0, 0.012), (0, 0, 0.030)], [0.036, 0.036], WOOD, m=10)
sack = t
O = [x.make() for x in (axe, hammer, broom, fork, paddle, basket, sack)]
print("@@", {o.name: len(o.data.polygons) for o in O})
bpy.ops.object.select_all(action="SELECT")
bpy.ops.export_scene.fbx(
    filepath=str(out / "TownTools.fbx"),
    use_selection=True,
    object_types={"MESH"},
    apply_scale_options="FBX_SCALE_UNITS",
    add_leaf_bones=False,
    bake_anim=False,
    mesh_smooth_type="OFF",
    use_mesh_modifiers=False,
    path_mode="STRIP",
)
