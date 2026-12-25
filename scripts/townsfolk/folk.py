"""Common ground: characters as plain arrays. Metres, x = the figure's left, y = back, z = up (it looks along -y)."""

import math, pathlib, sys
import numpy as np
import bpy, bmesh
from mathutils import Matrix, Vector
from PIL import Image

ROOT = pathlib.Path(__file__).resolve().parents[2] / "medival_combat/Assets/_Project"
CH = ROOT / "Models/Characters"


class Part:
    """V n,3 | F m,3 | UV m,3,2 | N m,3,3 | W n,b (columns: BONES of the rig) | P m: number of the picture"""

    def __init__(s, V, F, UV, N, W, P, D=None):
        s.V, s.F, s.UV, s.N, s.W, s.P = V, F, UV, N, W, P
        s.D = np.zeros(len(F), int) if D is None else D

    def keep(s, m):
        m = np.asarray(m)
        f = s.F[m]
        u, inv = np.unique(f, return_inverse=True)
        return Part(s.V[u].copy(), inv.reshape(-1, 3), s.UV[m].copy(), s.N[m].copy(), s.W[u].copy(), s.P[m].copy(), s.D[m].copy())

    def copy(s):
        return Part(*(a.copy() for a in (s.V, s.F, s.UV, s.N, s.W, s.P, s.D)))

    def dyed(s, k):
        s.D[:] = k
        return s

    def centres(s):
        return s.V[s.F].mean(1)


def join(*ps):
    o = 0
    F = []
    for p in ps:
        F.append(p.F + o)
        o += len(p.V)
    return Part(
        np.concatenate([p.V for p in ps]), np.concatenate(F), *(np.concatenate([getattr(p, k) for p in ps]) for k in ("UV", "N", "W", "P", "D"))
    )


def weld(p, digits=4):
    """for each vertex the number of its place"""
    _, inv = np.unique(np.round(p.V, digits), axis=0, return_inverse=True)
    return inv.ravel()


def pieces(p):
    at = weld(p)
    n = at.max() + 1
    root = np.arange(n)
    e = np.concatenate([at[p.F[:, [0, 1]]], at[p.F[:, [1, 2]]]])
    while True:  # label propagation
        lo = np.minimum(root[e[:, 0]], root[e[:, 1]])
        new = root.copy()
        np.minimum.at(new, e[:, 0], lo)
        np.minimum.at(new, e[:, 1], lo)
        new = new[new]
        if (new == root).all():
            break
        root = new
    return root[at[p.F[:, 0]]]


def smooth_normals(p, digits=4):
    at = weld(p, digits)
    t = p.V[p.F]
    n = np.cross(t[:, 1] - t[:, 0], t[:, 2] - t[:, 0])
    s = np.zeros((at.max() + 1, 3))
    for k in range(3):
        np.add.at(s, at[p.F[:, k]], n)
    s /= np.maximum(np.linalg.norm(s, axis=1, keepdims=True), 1e-12)
    return s[at[p.F]]


class Rig:
    pass


def load(name):
    """(rig, part) of one of the project's characters; the rig's own objects stay in the Blender scene"""
    before = set(bpy.data.objects)
    path = next(CH.glob(f"*/{name}/{name}.fbx"))
    bpy.ops.import_scene.fbx(filepath=str(path))
    new = [o for o in bpy.data.objects if o not in before]
    arm = next(o for o in new if o.type == "ARMATURE")
    me = next(o for o in new if o.type == "MESH")
    for b in arm.pose.bones:
        b.matrix_basis = Matrix.Identity(4)
    arm.animation_data_clear()
    bpy.context.view_layer.update()
    r = Rig()
    r.name = name
    r.arm = arm
    r.obj = me
    r.bones = [b.name for b in arm.data.bones]
    r.col = {n: i for i, n in enumerate(r.bones)}
    r.world = np.array(arm.matrix_world)
    r.head = {b.name: np.array(arm.matrix_world @ b.head_local) for b in arm.data.bones}
    r.parent = {b.name: b.parent.name if b.parent else None for b in arm.data.bones}
    d = me.data
    d.calc_loop_triangles()
    mw = np.array(me.matrix_world)
    V = np.empty(len(d.vertices) * 3)
    d.vertices.foreach_get("co", V)
    V = V.reshape(-1, 3) @ mw[:3, :3].T + mw[:3, 3]
    nt = len(d.loop_triangles)
    F = np.empty(nt * 3, int)
    d.loop_triangles.foreach_get("vertices", F)
    L = np.empty(nt * 3, int)
    d.loop_triangles.foreach_get("loops", L)
    UV = np.empty(len(d.loops) * 2)
    d.uv_layers.active.data.foreach_get("uv", UV)
    UV = UV.reshape(-1, 2)[L].reshape(-1, 3, 2)
    N = np.empty(len(d.loops) * 3)
    d.corner_normals.foreach_get("vector", N)
    N = N.reshape(-1, 3)[L] @ np.linalg.inv(mw[:3, :3])
    N /= np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9)
    N = N.reshape(-1, 3, 3)
    W = np.zeros((len(V), len(r.bones)))
    g = {x.index: r.col.get(x.name) for x in me.vertex_groups}
    for v in d.vertices:
        for q in v.groups:
            if g[q.group] is not None:
                W[v.index, g[q.group]] = q.weight
    W /= np.maximum(W.sum(1, keepdims=True), 1e-9)
    r.path = path
    return r, Part(V, F.reshape(-1, 3), UV, N, W, np.zeros(nt, int))


def picture(name, kind="BaseColor"):
    p = next(CH.glob(f"*/{name}/{name}.fbx")).with_name(f"{name}_{kind}.png")
    return np.asarray(Image.open(p).convert("RGBA"), np.float32) / 255 if p.exists() else None


def colours(p, pic):
    """the picture's colour in the middle of each face"""
    c = p.UV.mean(1) % 1
    n = len(pic)
    return pic[((1 - c[:, 1]) * (n - 1)).astype(int), (c[:, 0] * (n - 1)).astype(int)]
