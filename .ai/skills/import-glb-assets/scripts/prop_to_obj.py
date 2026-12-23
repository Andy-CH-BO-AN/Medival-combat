"""Blender: turns a prop GLB (weapon, shield) into one OBJ and three PBR textures for Unity.

  Blender -b --factory-startup -P prop_to_obj.py -- IN.glb OUTDIR NAME --length 1.5 --grip 0.15 [--turn]
  Blender -b --factory-startup -P prop_to_obj.py -- IN.glb OUTDIR NAME --height 0.9 --shield
  Blender -b --factory-startup -P prop_to_obj.py -- IN.glb OUTDIR NAME --length 1.65 --bow-tips 0.683,-0.692 --bow-string 0.298 --drop string

The GLB must have PNG or JPEG textures (run glb_to_png_textures.py first for KTX2).

Weapon: long axis +Y as in the file, scaled to --length metres overall, origin at --grip (metres along
the original +Y, before scaling). --turn spins it half a turn about its long axis (a one-sided blade
whose edge comes out on the wrong side in Unity: OBJ import mirrors X).
--shaft 0.022 --shaft-end 0.65 slims a haft too thick for a hand to that radius, from the butt up to
0.65 m past the grip, and centres it on the grip; the head keeps its size.
Shield: face +Z, up +Y, --height metres tall, origin 4 cm behind the middle of its back.
Bow: in the file its limbs along +Y, the shot along -Z and the grip at the origin; leave its string out
(--drop), the game draws its own. --bow-tips: how high the string's two ends are, --bow-string: how far
it is behind the grip, both in the file's units. The limbs are let out, by the rule with which the game
bends them, until the string stands where the game has it (0.155 m behind the grip). Comes out in the
Bow component's space, limbs along Z and the shot along +Y, and prints the tips for its prefab.

Several meshes become one; several materials become one, their textures side by side in an atlas (their
UVs must stay within 0..1, which is checked). Writes NAME.obj, NAME_BaseColor.png, NAME_Normal.png
(OpenGL) and NAME_MetallicSmoothness.png (RGB metal, A smoothness), and prints the width along the
long axis so the blade's start and end can be read off.
"""
import argparse
import math
import os
import sys

import bpy
import numpy as np

p = argparse.ArgumentParser()
p.add_argument('src'), p.add_argument('out'), p.add_argument('name')
p.add_argument('--length', type=float), p.add_argument('--grip', type=float, default=0.0)
p.add_argument('--height', type=float), p.add_argument('--shield', action='store_true')
p.add_argument('--turn', action='store_true')
p.add_argument('--shaft', type=float), p.add_argument('--shaft-end', type=float)
p.add_argument('--bow-tips'), p.add_argument('--bow-string', type=float)
p.add_argument('--drop', action='append', default=[], help='leave out meshes whose name contains this')
a = p.parse_args(sys.argv[sys.argv.index('--') + 1:])
os.makedirs(a.out, exist_ok=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=a.src)
objects = [o for o in bpy.context.scene.objects if o.type == 'MESH' and not any(d in o.name for d in a.drop)]
materials = []
for o in objects:
    for m in o.data.materials:
        if m not in materials:
            materials.append(m)


def image_of(socket):
    """The image feeding a socket, through whatever nodes the importer put between."""
    seen, todo = set(), [l.from_node for l in socket.links]
    while todo:
        n = todo.pop()
        if n in seen:
            continue
        seen.add(n)
        if n.type == 'TEX_IMAGE':
            return n.image
        todo += [l.from_node for i in n.inputs for l in i.links]
    return None


def pixels(image, size, fallback):
    if image is None:
        return np.tile(np.array(fallback, np.float32), (size[1], size[0], 1))
    image.colorspace_settings.name = 'Non-Color'
    if tuple(image.size) != tuple(size):
        image.scale(*size)
    return np.array(image.pixels[:], np.float32).reshape(size[1], size[0], 4)


tiles = []
for m in materials:
    b = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
    maps = [image_of(b.inputs[k]) for k in ('Base Color', 'Normal', 'Metallic')]
    size = max((tuple(i.size) for i in maps if i), default=(512, 512))
    colour = list(b.inputs['Base Color'].default_value)
    mr = (1.0, b.inputs['Roughness'].default_value, b.inputs['Metallic'].default_value, 1.0)
    tiles.append((size, pixels(maps[0], size, colour), pixels(maps[1], size, (.5, .5, 1, 1)), pixels(maps[2], size, mr)))

cols = math.ceil(math.sqrt(len(tiles)))
rows = math.ceil(len(tiles) / cols)
w, h = max(t[0][0] for t in tiles), max(t[0][1] for t in tiles)


def atlas(k):
    sheet = np.zeros((rows * h, cols * w, 4), np.float32)
    for i, t in enumerate(tiles):
        img = t[k]
        sy, sx = h // img.shape[0], w // img.shape[1]
        sheet[i // cols * h:(i // cols + 1) * h, i % cols * w:(i % cols + 1) * w] = img.repeat(sy, 0).repeat(sx, 1)
    return sheet


def save(px, suffix):
    out = bpy.data.images.new('out', px.shape[1], px.shape[0], alpha=True)
    out.colorspace_settings.name = 'Non-Color'
    out.pixels = px.ravel().tolist()
    out.filepath_raw = os.path.join(a.out, a.name + suffix)
    out.file_format = 'PNG'
    out.save()


base, normal, mr = atlas(1), atlas(2), atlas(3)
base[..., 3] = normal[..., 3] = 1.0
ms = np.repeat(mr[..., 2:3], 4, 2)
ms[..., 3] = 1.0 - mr[..., 1]
save(base, '_BaseColor.png'), save(normal, '_Normal.png'), save(ms, '_MetallicSmoothness.png')

corners, faces, index = [], [], {}
low, high = 9.0, -9.0
for o in objects:
    me = o.data
    me.calc_loop_triangles()
    mat, rot = o.matrix_world, o.matrix_world.to_3x3().inverted().transposed()
    uv = me.uv_layers.active.data
    for t in me.loop_triangles:
        tile = materials.index(me.materials[t.material_index])
        face = []
        for li in t.loops:
            v = mat @ me.vertices[me.loops[li].vertex_index].co
            n = (rot @ me.corner_normals[li].vector).normalized()
            u = uv[li].uv
            low, high = min(low, u.x, u.y), max(high, u.x, u.y)
            # Blender is Z up; back to the file's Y up.
            key = tuple(round(c, 6) for c in (v.x, v.z, -v.y, n.x, n.z, -n.y,
                                              (tile % cols + u.x) / cols, (tile // cols + u.y) / rows))
            face.append(index.setdefault(key, len(index)))
        faces.append(face)
c = np.array(list(index), np.float64)
if len(tiles) > 1 and (low < -1e-3 or high > 1.001):
    sys.exit(f'UVs run {low:.3f}..{high:.3f}: outside 0..1 they cannot share an atlas')

if a.shield:
    y0 = (c[:, 1].min() + c[:, 1].max()) / 2
    s = a.height / (c[:, 1].max() - c[:, 1].min())
    middle = (abs(c[:, 0]) < .05) & (abs(c[:, 1] - y0) < .05)
    c[:, 1] -= y0
    c[:, 2] -= c[middle, 2].min() - .04 / s
elif a.bow_tips:
    STRING, STIFF, BACK, IN = .151, .16, .3, .14  # Bow.cs: BraceHeight less the string's half width, StiffHalf, tipBend
    ends = np.array([float(t) for t in a.bow_tips.split(',')])
    c[:, :6] = c[:, [0, 2, 1, 3, 5, 4]] * (1, -1, 1, 1, -1, 1)
    grip = c[abs(c[:, 2]) < .05]
    c[:, 1] -= (grip[:, 1].min() + grip[:, 1].max()) / 2

    def let_out(points, tip, k):
        """points (n x 3) scaled by k, with the limbs let out until the string is STRING behind the grip"""
        q = points * k
        slack = (a.bow_string * k - STRING) / BACK
        share = np.clip((abs(q[:, 2]) - STIFF) / (tip * k - STIFF), 0, 1) ** 2 * slack
        q[:, 1] += BACK * share
        q[:, 2] += np.sign(q[:, 2]) * IN * share
        return q

    s = 1.0
    for _ in range(40):
        z = let_out(c[:, :3], ends.max(), s)[:, 2]
        s *= a.length / (z.max() - z.min())
    c[:, :3] = let_out(c[:, :3], ends.max(), s)
    for name, tip in zip(('topTip', 'bottomTip'), ends):
        print(f'PROP  {name} (0, {-STRING}, {let_out(np.array([[0, 0, tip]]), ends.max(), s)[0, 2]:.3f})')
    s = 1.0
else:
    s = a.length / (c[:, 1].max() - c[:, 1].min())
    c[:, 1] -= a.grip
c[:, :3] *= s
if a.shaft:
    # The haft's middle and thickness, from its plain stretches (bands and rivets stand out of it).
    part = c[(c[:, 1] > c[:, 1].min() + .1) & (c[:, 1] < a.shaft_end - .05)]
    mid = [np.percentile(part[:, k], [5, 95]).mean() for k in (0, 2)]
    radius = np.percentile(np.hypot(part[:, 0] - mid[0], part[:, 2] - mid[1]), 90)
    share = np.clip((a.shaft_end - c[:, 1]) / .06, 0, 1)
    k = 1 + (min(1, a.shaft / radius) - 1) * share
    for axis, m in zip((0, 2), mid):
        c[:, axis] = (c[:, axis] - m) * k + m * (1 - share)
    print(f'PROP  haft radius {radius:.3f} -> {a.shaft}, moved by {-mid[0]:.3f} {-mid[1]:.3f}')
if a.turn:
    c[:, [0, 2, 3, 5]] *= -1

with open(os.path.join(a.out, a.name + '.obj'), 'w') as f:
    f.write(f'o {a.name}\n')
    for v in c:
        f.write('v %.6f %.6f %.6f\n' % tuple(v[:3]))
    for v in c:
        f.write('vt %.6f %.6f\n' % tuple(v[6:]))
    for v in c:
        f.write('vn %.6f %.6f %.6f\n' % tuple(v[3:6]))
    for face in faces:
        f.write('f ' + ' '.join(f'{i + 1}/{i + 1}/{i + 1}' for i in face) + '\n')

lo, hi = c[:, :3].min(0), c[:, :3].max(0)
print(f'PROP {a.name}: {len(faces)} tris, {len(tiles)} material(s), scale {s:.4f}, '
      f'x {lo[0]:.3f}..{hi[0]:.3f} y {lo[1]:.3f}..{hi[1]:.3f} z {lo[2]:.3f}..{hi[2]:.3f}')
if not a.shield and not a.bow_tips:
    print('PROP  along +Y, x from..to:', ' '.join(
        f'{y:.2f}:{r[:, 0].min():+.3f}{r[:, 0].max():+.3f}' for y in np.arange(lo[1], hi[1], .05)
        if len(r := c[(c[:, 1] >= y) & (c[:, 1] < y + .05)])))
