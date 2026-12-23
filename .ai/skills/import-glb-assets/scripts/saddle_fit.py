"""Fits a harness that was modelled for another back onto this animal, in the standing pose (mount_to_fbx.py --fit).

The harness is wrapped round the trunk: each of its points keeps its angle round the body's long axis (nose along
-Y) and moves in or out until the harness's inner face lies a small gap off the skin, so the leather keeps its
own thickness, raised cantle and pommel. It is also centred on the trunk, which may stand bent to one side.
The lowest part (the stirrups) moves as one piece with the end of its strap. It follows the bones of the back
under it. A pad is sewn under the seat and, if asked, the girth such models lack round the belly. Every level of detail gets the same.
"""
import math

import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree

STEP_Y, STEP_A = 0.015, math.radians(3)


def tree_of(mesh):
    mesh.calc_loop_triangles()
    return BVHTree.FromPolygons([v.co for v in mesh.vertices], [list(t.vertices) for t in mesh.loop_triangles])


def smooth(grid, sigma_y, sigma_a):
    """Gaussian over (y, angle), the angle going round; cells without a value (nan) are filled from those beside them."""
    have = ~np.isnan(grid)
    value, weight = np.where(have, grid, 0.0), have.astype(float)
    for axis, sigma in ((0, sigma_y), (1, sigma_a)):
        reach = int(3 * sigma) + 1
        out_v, out_w = np.zeros_like(value), np.zeros_like(weight)
        for k in range(-reach, reach + 1):
            g = math.exp(-0.5 * (k / sigma) ** 2)
            v, w = np.roll(value, k, axis), np.roll(weight, k, axis)
            if axis == 0 and k:  # along the body nothing comes round from the other end
                edge = slice(0, k) if k > 0 else slice(k, None)
                v[edge], w[edge] = 0, 0
            out_v += g * v
            out_w += g * w
        value, weight = out_v, out_w
    out = np.where(weight > 1e-3, value / np.maximum(weight, 1e-9), np.nan)
    if np.isnan(out).any():
        return smooth(out, sigma_y * 2, sigma_a * 2) * np.isnan(out) + np.nan_to_num(out)
    return out


class Trunk:
    def __init__(self, bodies, harness):
        self.bodies = [tree_of(m) for m in bodies]
        points = np.array([v.co for m in harness for v in m.vertices])
        self.lowest = float(points[:, 2].min())
        self.y0, self.y1 = points[:, 1].min() - 0.06, points[:, 1].max() + 0.06
        self.ys = np.arange(self.y0, self.y1 + STEP_Y, STEP_Y)
        self.angles = np.arange(-math.pi, math.pi, STEP_A)
        # The axis: a third of a metre under the crest of the back, midway between the flanks.
        top = []
        for y in self.ys:
            hits = [t.ray_cast(Vector((x, y, 5.0)), Vector((0, 0, -1)))[0] for t in self.bodies for x in (-.12, -.06, 0, .06, .12)]
            top.append(max((h.z for h in hits if h), default=np.nan))
        top = smooth(np.array(top)[:, None], 6, 0.3)[:, 0]
        self.z = top - 0.3
        middle = []
        for y, z in zip(self.ys, self.z):
            ends = [self.cast((0.0, y, z), a) for a in (math.pi / 2, -math.pi / 2)]
            middle.append((ends[0] - ends[1]) / 2 if None not in ends else np.nan)
        self.x = smooth(np.array(middle)[:, None], 6, 0.3)[:, 0]
        self.radius = np.array([[self.cast((x, y, z), a) or np.nan for a in self.angles]
                                for y, x, z in zip(self.ys, self.x, self.z)])
        self.radius = smooth(self.radius, 0.6, 0.6)

    def cast(self, origin, angle):
        """How far the skin is from a point inside the trunk; the outermost of the levels of detail."""
        ray = Vector((math.sin(angle), 0, math.cos(angle)))
        far = [t.ray_cast(Vector(origin), ray, 0.8)[3] for t in self.bodies]
        return max((d for d in far if d is not None), default=None)

    def look_up(self, grid, y, angle):
        i = min(max((y - self.y0) / STEP_Y, 0), len(self.ys) - 1.001)
        j = ((angle + math.pi) / STEP_A) % len(self.angles)
        i0, j0, n = int(i), int(j), len(self.angles)
        u, v = i - i0, j - j0
        a = grid[i0, j0 % n] * (1 - v) + grid[i0, (j0 + 1) % n] * v
        b = grid[i0 + 1, j0 % n] * (1 - v) + grid[i0 + 1, (j0 + 1) % n] * v
        return float(a * (1 - u) + b * u)

    def axis(self, y):
        return float(np.interp(y, self.ys, self.x)), float(np.interp(y, self.ys, self.z))

    def place(self, y, angle, radius):
        x, z = self.axis(y)
        return Vector((x + radius * math.sin(angle), y, z + radius * math.cos(angle)))


def back_weights(body_object, mesh, trunk):
    """For any place along the back: which bones carry the skin on top of it there."""
    names = {g.index: g.name for g in body_object.vertex_groups}
    y, share = [], []
    for v in mesh.vertices:
        x, z = trunk.axis(v.co.y)
        if trunk.y0 - 0.1 < v.co.y < trunk.y1 + 0.1 and abs(math.atan2(v.co.x - x, v.co.z - z)) < math.radians(40):
            y.append(v.co.y)
            share.append({names[g.group]: g.weight for g in v.groups})
    y = np.array(y)

    def at(where):
        close = np.exp(-0.5 * ((y - where) / 0.07) ** 2)
        mix = {}
        for i in np.nonzero(close > 0.05)[0]:
            for name, w in share[i].items():
                mix[name] = mix.get(name, 0) + w * close[i]
        return mix

    return at


def weigh(obj, mesh, index, mix):
    best = sorted(mix.items(), key=lambda x: -x[1])[:4]
    whole = sum(w for _, w in best)
    for g in [g.group for g in mesh.vertices[index].groups]:
        obj.vertex_groups[g].remove([index])
    for name, w in best:
        (obj.vertex_groups.get(name) or obj.vertex_groups.new(name=name)).add([index], w / whole, 'REPLACE')


def plain_leather(mesh):
    """A place in the harness's texture to colour new leather from: the middle of a patch of its commonest colour."""
    node = next((n for n in mesh.materials[0].node_tree.nodes if n.type == 'BSDF_PRINCIPLED'), None)
    link = node and next(iter(node.inputs['Base Color'].links), None)
    image = link and getattr(link.from_node, 'image', None)
    if image is None:
        return (0.0, 0.0)
    w, h = image.size
    px = np.array(image.pixels[:], np.float32).reshape(h, w, 4)[::8, ::8, :3]
    tone = (px * 31).astype(int)
    keys = tone[..., 0] * 1024 + tone[..., 1] * 32 + tone[..., 2]
    values, counts = np.unique(keys, return_counts=True)
    same = keys == values[counts.argmax()]
    for size in (12, 6, 3, 1):
        total = np.pad(same.astype(int).cumsum(0).cumsum(1), ((1, 0), (1, 0)))
        full = np.argwhere(total[size:, size:] - total[:-size, size:] - total[size:, :-size] + total[:-size, :-size] == size * size)
        if len(full):
            row, column = full[len(full) // 2] + size / 2
            return (float(column * 8 / w), float(row * 8 / h))
    return (0.0, 0.0)


def sew(trunk, obj, grid, uv_at, weights):
    """Adds a strip of leather to the harness from rows of (y, angle, height off the skin), outer face away from the trunk."""
    import bmesh
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    uv = bm.loops.layers.uv.active
    start = len(bm.verts)
    rows, ys = [], []
    for row in grid:
        rows.append([bm.verts.new(trunk.place(y, a, trunk.look_up(trunk.radius, y, a) + lift)) for y, a, lift in row])
        ys += [y for y, _, _ in row]
    faces = []
    for i in range(len(rows) - 1):
        for j in range(len(rows[0]) - 1):
            face = bm.faces.new([rows[i][j], rows[i + 1][j], rows[i + 1][j + 1], rows[i][j + 1]])
            face.material_index, face.smooth = 0, True
            faces.append((face, i, j))
    bm.normal_update()
    out = 0.0
    for face, _, _ in faces:
        mid = face.calc_center_median()
        x, z = trunk.axis(mid.y)
        out += face.normal.dot(Vector((mid.x - x, 0, mid.z - z)).normalized()) * face.calc_area()
    for face, i, j in faces:
        if out < 0:
            face.normal_flip()
        if uv:
            for loop in face.loops:
                loop[uv].uv = (uv_at[0] + 0.003 * (loop.vert in (rows[i + 1][j], rows[i + 1][j + 1])),
                               uv_at[1] + 0.003 * (loop.vert in (rows[i][j + 1], rows[i + 1][j + 1])))
    bm.verts.index_update()
    added = [v.index for v in bm.verts][start:]
    bm.to_mesh(obj.data)
    bm.free()
    for i, y in zip(added, ys):
        weigh(obj, obj.data, i, weights(y))


def girth(trunk, at_y, width, gap, coarse):
    """A band from under one side of the pad, round the belly, to under the other."""
    steps = 18 if coarse else 40
    first = math.radians(52)
    across = ((-.5, -.006), (-.4, gap), (0, gap + .006), (.4, gap), (.5, -.006))
    return [[(at_y + dy * width, (first + (2 * math.pi - 2 * first) * k / steps + math.pi) % (2 * math.pi) - math.pi, lift)
             for dy, lift in across] for k in range(steps + 1)]


def pad(front, back, thick, coarse):
    """A blanket between the saddle and the back, so that no daylight shows under the leather."""
    long, round_ = (12, 12) if coarse else (30, 28)
    rows = []
    for i in range(long + 1):
        u = 2 * i / long - 1
        half = math.radians(64) * (1 - 0.3 * abs(u) ** 6)  # rounded corners
        edge_y = i in (0, long)
        row = []
        for j in range(round_ + 1):
            w = 2 * j / round_ - 1
            edge_a = j in (0, round_)
            rim = i in (1, long - 1) or j in (1, round_ - 1)
            lift = -.006 if edge_y or edge_a else thick * (0.75 if rim else 1)
            row.append(((front + back) / 2 + u * (back - front) / 2, w * half, lift))
        rows.append(row)
    return rows


def fit(lods, standing, harness_names, gap, under, hang, girth_at, girth_width, seat):
    """Fits the meshes named in harness_names; returns how far the rider's seat moved (x, z)."""
    pairs = [(next(o for o in parts if o.name in harness_names), next(o for o in parts if o.name not in harness_names)) for parts in lods]
    for o in sum(lods, []):
        o.data = standing[o.name]
    trunk = Trunk([body.data for _, body in pairs], [h.data for h, _ in pairs])
    first = pairs[0][0].data
    own = tree_of(first)
    hung = trunk.lowest + hang

    # How far the inner face of the harness is from its own axis (x = 0), and so how far each place must move.
    inner = np.full_like(trunk.radius, np.nan)
    for i, (y, z) in enumerate(zip(trunk.ys, trunk.z)):
        for j, a in enumerate(trunk.angles):
            ray = Vector((math.sin(a), 0, math.cos(a)))
            hit = own.ray_cast(Vector((0, y, z)), ray, 1.0)
            if hit[0] is not None and hit[0].z >= hung:
                inner[i, j] = hit[3]
    # Under the seat the saddle rides higher, on its pad; flaps and straps lie close.
    off = gap + (under - gap) * np.clip((math.radians(80) - np.abs(trunk.angles)) / math.radians(30), 0, 1)
    move = smooth(trunk.radius + off - inner, 2.0, 2.5)
    seated = [j for j, a in enumerate(trunk.angles) if abs(abs(a) - math.radians(30)) < STEP_A]
    under_seat = trunk.ys[(~np.isnan(inner[:, seated])).any(1)]

    def moved(co):
        x, z = trunk.axis(co.y)
        a = math.atan2(co.x, co.z - z)
        r = math.hypot(co.x, co.z - z) + trunk.look_up(move, co.y, a)
        r = max(r, trunk.look_up(trunk.radius, co.y, a) + gap * 0.5)
        return trunk.place(co.y, a, r)

    # The stirrups: on each side the whole of what hangs lowest goes where the strap above it goes.
    ride = {}
    for side in (-1, 1):
        ends = [v.co for v in first.vertices if v.co.x * side > 0 and hung <= v.co.z < hung + 0.05]
        if ends:
            top = sum(ends, Vector()) / len(ends)
            ride[side] = (moved(top) - top, top.y)

    before = own.ray_cast(Vector((0, seat.y, 5)), Vector((0, 0, -1)))[0]
    after = None
    for (h, body), coarse in zip(pairs, (False, False, True)):
        mesh = h.data
        weights = back_weights(body, body.data, trunk)
        for v in mesh.vertices:
            if v.co.z < hung:
                by, at = ride[1 if v.co.x > 0 else -1]
                v.co += by
            else:
                at = v.co.y
                v.co = moved(v.co)
            weigh(h, mesh, v.index, weights(at))
        mesh.update()
        if after is None:
            after = tree_of(mesh).ray_cast(Vector((trunk.axis(seat.y)[0], seat.y, 5)), Vector((0, 0, -1)))[0]
        leather = plain_leather(mesh)
        sew(trunk, h, pad(under_seat[0] + 0.015, under_seat[-1] - 0.015, under - 0.004, coarse), leather, weights)
        if girth_at is not None:
            sew(trunk, h, girth(trunk, seat.y - girth_at, girth_width, gap * (1.5 if coarse else 1.1), coarse), leather, weights)
    x = trunk.axis(seat.y)[0]
    z = after.z - before.z if before and after else 0.0
    print(f'MOUNT fit: trunk {x:+.3f} m to the side of the harness, seat moved {z:+.3f} m up')
    return x, z
