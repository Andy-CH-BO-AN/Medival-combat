"""Blender: gives the thin sheets of character FBX files a back of their own, in place.

  Blender -b --factory-startup -P add_backs.py -- A.fbx [B.fbx ...] [--all] [--check]

Soldiers are drawn from the front only (_Cull: Back). Armour and cloth of generated models are shells
with an inner and an outer skin a few millimetres apart, and in a pose the inner one comes through the
outer one. Drawn from both sides it would show there as a pale patch, because its back is lit as if it
looked the other way.

Drawn from the front only, a single sheet (the edge of a cloak, hair) or a face made inside out would be
a hole. So two kinds of faces get a copy that looks the other way:
- those whose back can be seen from outside the model as it stands;
- those of a single sheet, whose back shows only when the cloth moves: straight behind them there is
  open air and then the front of something, or nothing. Behind the skin of a shell is the other skin,
  seen from its inside.
--all gives every face a back, for a model with a cloak of loose strips that still tears open in motion.
Copies are added at the end: everything that was in the file stays as it was. Run twice, it adds
nothing the second time. --check only counts.
"""
import math
import sys

import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from io_scene_fbx import data_types, encode_bin, parse_fbx

args = sys.argv[sys.argv.index('--') + 1:]
check, everything = '--check' in args, '--all' in args
WAYS = 96  # directions looked in from each face
ways = []
for i in range(WAYS):
    z = 1 - (2 * i + 1) / WAYS
    ways.append(Vector((math.sqrt(1 - z * z) * math.cos(i * 2.39996), math.sqrt(1 - z * z) * math.sin(i * 2.39996), z)))

ADD = {data_types.BOOL: 'add_bool', data_types.CHAR: 'add_char', data_types.INT8: 'add_int8', data_types.INT16: 'add_int16',
       data_types.INT32: 'add_int32', data_types.INT64: 'add_int64', data_types.FLOAT32: 'add_float32',
       data_types.FLOAT64: 'add_float64', data_types.BYTES: 'add_bytes', data_types.STRING: 'add_string',
       data_types.INT32_ARRAY: 'add_int32_array', data_types.INT64_ARRAY: 'add_int64_array',
       data_types.FLOAT32_ARRAY: 'add_float32_array', data_types.FLOAT64_ARRAY: 'add_float64_array',
       data_types.BOOL_ARRAY: 'add_bool_array', data_types.BYTE_ARRAY: 'add_byte_array'}


def child(e, name):
    return next((c for c in e.elems if c.id == name), None)


def write(path, root, version):
    def copy(e):
        out = encode_bin.FBXElem(e.id)
        for kind, value in zip(e.props_type, e.props):
            getattr(out, ADD[kind])(value)
        out.elems.extend(copy(c) for c in e.elems)
        return out
    with encode_bin.FBXElem.enable_multithreading_cm():
        tree = copy(root)
    encode_bin.write(path, tree, version)


def seen(points, faces):
    """For each face its area, from how many directions its front and its back are seen from outside, and
    whether it is a single sheet (1 or 0)."""
    bvh = BVHTree.FromPolygons(points, faces)
    size = max(max(p[i] for p in points) - min(p[i] for p in points) for i in range(3))
    result = np.zeros((len(faces), 4))
    for k, f in enumerate(faces):
        n = Vector()
        for i in range(1, len(f) - 1):
            n += (points[f[i]] - points[f[0]]).cross(points[f[i + 1]] - points[f[0]])
        if n.length < 1e-10 * size * size:
            continue
        result[k, 0] = n.length / 2
        n.normalize()
        middle = sum((points[i] for i in f), Vector()) / len(f)
        for way in ways:
            up = way.dot(n)
            if abs(up) > .15 and bvh.ray_cast(middle + n * math.copysign(5e-5 * size, up), way, 5 * size)[0] is None:
                result[k, 1 if up > 0 else 2] += 1
        side = n.orthogonal().normalized() * .3
        open_air = 0
        for way in (-n, side - n, -side - n, n.cross(side) - n, -n.cross(side) - n):
            _, normal, hit, _ = bvh.ray_cast(middle - n * (5e-5 * size), way.normalized(), 5 * size)
            open_air += hit is None or normal.dot(way) < 0
        result[k, 3] = open_air >= 4
    return result


def add_backs(geometry, path):
    index = child(geometry, b'PolygonVertexIndex').props[0]
    p = child(geometry, b'Vertices').props[0]
    points = [Vector(p[i:i + 3]) for i in range(0, len(p), 3)]
    starts, faces, now = [], [], []
    for i, v in enumerate(index):
        now.append(v if v >= 0 else ~v)
        if v < 0:
            starts.append(i - len(now) + 1)
            faces.append(tuple(now))
            now = []

    def turned(f):  # the same corners the other way round, from the lowest one on
        f = f[::-1]
        i = f.index(min(f))
        return f[i:] + f[:i]
    there, own, backed = set(), [], set()
    for k, f in enumerate(faces):  # backs from an earlier run do not count as part of the model
        if turned(f) in there:
            backed.add(turned(f))
        else:
            there.add(turned(turned(f)))
            own.append(k)
    views = np.zeros((len(faces), 4))
    views[own] = seen(points, [faces[k] for k in own])
    bare = [k for k in own if (everything or views[k, 2] or views[k, 3]) and turned(turned(faces[k])) not in backed]
    print(f'BACKS {path.split("/")[-1]}: {len(faces)} faces, {len(bare)} get a back '
          f'({views[bare, 0].sum() / views[:, 0].sum():.2%} of the skin)')
    if check or not bare:
        return False

    corner, face = [index], []  # what is kept per corner and per face
    normals = child(child(geometry, b'LayerElementNormal'), b'Normals').props[0]
    for layer in geometry.elems:
        kind = child(layer, b'MappingInformationType')
        if kind is None or kind.props[0] == b'AllSame':
            continue
        name = {b'LayerElementNormal': b'NormalsIndex', b'LayerElementUV': b'UVIndex', b'LayerElementSmoothing': b'Smoothing'}.get(layer.id)
        data = name and child(layer, name)
        if not data:
            sys.exit(f'{path}: {layer.id} is not handled')
        (face if kind.props[0] == b'ByPolygon' else corner).append(data.props[0])
        if name == b'NormalsIndex':
            place = data.props[0]
    opposite = {}
    for k in bare:
        n = len(faces[k])
        for c in range(starts[k] + n - 1, starts[k] - 1, -1):
            for data in corner[1:]:
                if data is not place:
                    data.append(data[c])
                    continue
                j = place[c]
                if j not in opposite:
                    opposite[j] = len(normals) // 3
                    normals.extend([-x for x in normals[3 * j:3 * j + 3]])
                place.append(opposite[j])
            v = faces[k][c - starts[k]]
            index.append(~v if c == starts[k] else v)
        for data in face:
            data.append(data[k])
    return True


for path in [a for a in args if not a.startswith('--')]:
    root, version = parse_fbx.parse(path)
    meshes = [e for e in child(root, b'Objects').elems if e.id == b'Geometry' and child(e, b'PolygonVertexIndex')]
    if any([add_backs(e, path) for e in meshes]):
        write(path, root, version)
