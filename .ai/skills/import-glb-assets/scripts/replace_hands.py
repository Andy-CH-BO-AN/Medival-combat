"""Blender: gives a character the hands and fingers of another one, in place.

  Blender -b --factory-startup -P replace_hands.py -- TARGET.fbx DONOR.fbx --colour TARGET_BaseColor.png
          [--tuck M] [--fit F] [--size F]

For a character whose hands are too coarse to close: a finger that is one long prism has no edge at its
joints, so it tears into shards when it bends, whatever the weights are.

1. The donor's hand (skin, finger bones, weights) is turned and scaled to lie where the target's lies:
   same wrist, same direction, same palm, same length.
2. The skin of the target's old hand is cut away. Its cuff or bracer stays: that is what is darker than
   the skin of the fingers. The new wrist reaches --tuck metres up into it,
   made as narrow as it has to be to stay inside.
3. The new skin takes its colour from the old one: each face gets the UVs of the nearest bit of old skin,
   so the texture stays as it is.

Both files need the bone names of character_to_fbx.py. Afterwards run add_backs.py on the target, reset
humanDescription in its .meta (the finger bones moved), and note the change in ATTRIBUTION.md.
"""
import argparse
import sys

import bpy
import bmesh
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree
from mathutils.geometry import barycentric_transform, closest_point_on_tri

p = argparse.ArgumentParser()
p.add_argument('target'), p.add_argument('donor')
p.add_argument('--colour', required=True, help='base colour texture of the target')
p.add_argument('--tuck', type=float, default=.03, help='how far the new wrist reaches up into the cuff, m')
p.add_argument('--fit', type=float, default=.8, help='width of the new wrist, as a share of the cuff')
p.add_argument('--size', type=float, default=1, help='length of the new hand, as a share of the old one')
a = p.parse_args(sys.argv[sys.argv.index('--') + 1:])
FINGERS = ('thumb', 'index', 'middle', 'ring', 'pinky')


def load(path):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=path)
    new = [o for o in bpy.data.objects if o not in before]
    return next(o for o in new if o.type == 'ARMATURE'), next(o for o in new if o.type == 'MESH')


def is_hand(name, side):
    return name == f'hand_{side}' or name.endswith(f'_{side}') and name.split('_')[0] in FINGERS


def weights(body, side):
    """How much of each vertex belongs to this hand."""
    mine = {g.index for g in body.vertex_groups if is_hand(g.name, side)}
    return np.array([sum(g.weight for g in v.groups if g.group in mine) for v in body.data.vertices])


def frame(arm, body, side, weight):
    """Where the hand lies in the world: a matrix with the wrist as origin, x to the fingertips, y across
    from the little finger to the index finger, and its length."""
    at = {b.name: arm.matrix_world @ b.head_local for b in arm.data.bones}
    wrist, across = at[f'hand_{side}'], at[f'index_01_{side}'] - at[f'pinky_01_{side}']
    skin = [body.matrix_world @ body.data.vertices[i].co for i in np.nonzero(weight > .5)[0]]
    x = (sum((at[f'{f}_01_{side}'] for f in FINGERS[1:]), Vector()) / 4 - wrist).normalized()
    y = (across - across.dot(x) * x).normalized()
    m = Matrix((x, y, x.cross(y))).transposed().to_4x4()
    m.translation = wrist
    return m, max((s - wrist).dot(x) for s in skin)


def section(points, x):
    """The middle and the half size, across the hand, of what lies around the distance x from the wrist."""
    near = points[np.argsort(abs(points[:, 0] - x))[:max(30, int((abs(points[:, 0] - x) < .008).sum()))], 1:]
    low, high = np.percentile(near, 4, axis=0), np.percentile(near, 96, axis=0)
    return (low + high) / 2, (high - low) / 2


bpy.ops.wm.read_factory_settings(use_empty=True)
arm, body = load(a.target)
donor_arm, donor = load(a.donor)
name = body.name
image = bpy.data.images.load(a.colour)
bright = np.array(image.pixels[:], np.float32).reshape(image.size[1], image.size[0], 4)
bright = np.where(bright[..., 0] - bright[..., 2] > .18 * bright[..., 0], bright[..., 0], 0)  # bright metal is no skin

pieces, moves, skin = [], {}, set()
for side in 'lr':
    old, new = weights(body, side), weights(donor, side)
    (to, length), (at, donor_length) = frame(arm, body, side, old), frame(donor_arm, donor, side, new)
    scale = a.size * length / donor_length
    move = to @ Matrix.Scale(scale, 4) @ at.inverted()
    moves[side] = move
    print(f'HAND {side}: {length:.3f} m long, donor {donor_length:.3f} m, scaled by {scale:.2f}')

    # The old hand: its skin gives the new one its colour, then it goes.
    mesh = body.data
    uv = mesh.uv_layers.active.data
    x = to.inverted() @ body.matrix_world
    hand = [f for f in mesh.polygons if all(old[i] > .2 for i in f.vertices)]
    shine, far = {}, []
    for f in hand:  # a face is as bright as its darkest spot, so that one with a bit of cuff on it is no skin
        corners = [uv[i].uv for i in f.loop_indices]
        middle = sum(corners, Vector((0, 0))) / len(corners)
        shine[f.index] = [bright[int(p.y % 1 * len(bright)) % len(bright), int(p.x % 1 * len(bright[0])) % len(bright[0])]
                          for p in [middle] + [middle.lerp(c, .6) for c in corners]]
        if (x @ f.center).x > length / 2:
            far.append(np.mean(shine[f.index]))
    limit = .75 * np.median(far)
    patches, cuff = [], []
    for f in hand:
        if np.mean(shine[f.index]) > limit:
            skin.add(f.index)
        else:
            cuff.append((x @ f.center).x)
        if min(shine[f.index]) > limit:
            loops = list(f.loop_indices)
            for k in range(1, len(loops) - 1):
                three = [loops[0], loops[k], loops[k + 1]]
                colours = [uv[i].uv.to_3d() for i in three]
                middle = sum(colours, Vector()) / 3
                patches.append(([x @ mesh.vertices[mesh.loops[i].vertex_index].co for i in three], [c.lerp(middle, .2) for c in colours]))
    tree = BVHTree.FromPolygons([c for corners, _ in patches for c in corners], [(3 * i, 3 * i + 1, 3 * i + 2) for i in range(len(patches))])

    # A cuff that belongs to the forearm alone ends where the skin starts.
    edge = np.percentile(cuff, 90) if cuff else min(c.x for corners, _ in patches for c in corners)
    sleeve = body.vertex_groups[f'lower_arm_{side}'].index
    tube = []  # the old wrist and its cuff
    for f in mesh.polygons:
        if all(old[i] > .5 or any(g.group == sleeve and g.weight > .3 for g in mesh.vertices[i].groups) for i in f.vertices):
            c = [x @ mesh.vertices[i].co for i in f.vertices]
            if -a.tuck - .02 < c[0].x < edge + .05 and c[0].yz.length < .09:
                tube += [c[0].lerp(c[k], u).lerp(c[k + 1], v) for k in range(1, len(c) - 1) for u in (.1, .4, .7, 1) for v in (0, .3, .6, .9)]
    tube = np.array(tube)
    print(f'     the cuff ends {edge:.3f} m from the wrist')

    # The new hand, with as much of the wrist as goes under the cuff.
    piece = donor.copy()
    piece.data = donor.data.copy()
    bpy.context.scene.collection.objects.link(piece)
    piece.parent = None
    piece.modifiers.clear()
    piece.matrix_world = Matrix()
    edit = bmesh.new()
    edit.from_mesh(piece.data)
    edit.transform(move @ donor.matrix_world)
    back = to.inverted()
    arm_only = {g.index for g in donor.vertex_groups if g.name in (f'hand_{side}', f'lower_arm_{side}') or is_hand(g.name, side)}
    layer = edit.verts.layers.deform.verify()
    out = [v for v in edit.verts if sum(w for g, w in v[layer].items() if g in arm_only) < .5 or (back @ v.co).x < -a.tuck]
    bmesh.ops.delete(edit, geom=out, context='VERTS')
    local = {v: back @ v.co for v in edit.verts}
    of_thumb = {g.index for g in donor.vertex_groups if g.name.startswith('thumb') and is_hand(g.name, side)}
    thumb = {v: sum(w for g, w in v[layer].items() if g in of_thumb) for v in local}  # keeps its shape
    skin_now = np.array([c for v, c in local.items() if thumb[v] < .3])
    for v, c in local.items():
        under = min(1, max(0, (edge + .03 - c.x) / .03))
        if under > 0:
            (middle, half), (at_new, half_new) = section(tube, c.x), section(skin_now, c.x)
            fit = np.minimum(1, a.fit * half / half_new)
            room = np.maximum(0, a.fit * half - fit * half_new)  # moved no further than it has to be
            inside = middle + np.clip(at_new - middle, -room, room) + (np.array(c.yz) - at_new) * fit
            under = under * under * (3 - 2 * under) * max(0, 1 - thumb[v])
            v.co = to @ Vector((c.x, *(np.array(c.yz) * (1 - under) + inside * under)))
    look = edit.loops.layers.uv.active
    for f in edit.faces:
        # One patch for a whole face: corners on two islands of the texture would smear everything between.
        middle = back @ f.calc_center_median()
        spot, normal, hit, _ = tree.find_nearest(middle)
        corners, colours = patches[hit]
        for loop in f.loops:
            local = back @ loop.vert.co
            local = closest_point_on_tri(local, *corners)  # never beyond the old skin
            loop[look].uv = barycentric_transform(local, *corners, *colours).to_2d()
    bmesh.ops.remove_doubles(edit, verts=edit.verts[:], dist=1e-5)
    edit.to_mesh(piece.data)
    for left_over in ('custom_normal', 'sharp_edge', 'sharp_face'):  # one smooth skin
        if left_over in piece.data.attributes:
            piece.data.attributes.remove(piece.data.attributes[left_over])
    edit.free()
    pieces.append(piece)

edit = bmesh.new()
edit.from_mesh(body.data)
edit.faces.ensure_lookup_table()
bmesh.ops.delete(edit, geom=[edit.faces[i] for i in skin], context='FACES')
edit.to_mesh(body.data)
edit.free()

bpy.context.view_layer.objects.active = arm
bpy.ops.object.mode_set(mode='EDIT')
for side in 'lr':
    for bone in donor_arm.data.bones:
        if not is_hand(bone.name, side) or bone.name == f'hand_{side}':
            continue
        move = arm.matrix_world.inverted() @ moves[side] @ donor_arm.matrix_world
        mine = arm.data.edit_bones[bone.name]
        mine.use_connect = False
        mine.head, mine.tail = move @ bone.head_local, move @ bone.tail_local
        mine.align_roll(move.to_3x3() @ bone.matrix_local.to_3x3().col[2])
    # A rig with a bone more at each fingertip than the donor has: it goes to the new tip. Left at the
    # old one it would tell the game that the finger points there.
    for finger in FINGERS:
        last = arm.data.edit_bones[f'{finger}_03_{side}']
        for tip in last.children:
            tip.use_connect = False
            tip.head, tip.tail = last.tail, last.tail + (last.tail - last.head) / 2
bpy.ops.object.mode_set(mode='OBJECT')

material = body.data.materials[0]
for piece in pieces:
    piece.data.materials.clear()
    piece.data.materials.append(material)
    for f in piece.data.polygons:
        f.material_index, f.use_smooth = 0, True
    piece.data.transform(body.matrix_world.inverted())
    piece.matrix_world = body.matrix_world
for o in (donor, donor_arm):
    bpy.data.objects.remove(o)
bpy.ops.object.select_all(action='DESELECT')
for o in pieces + [body]:
    o.select_set(True)
bpy.context.view_layer.objects.active = body
bpy.ops.object.join()
for group in [g for g in body.vertex_groups if g.name not in arm.data.bones]:
    body.vertex_groups.remove(group)
body.name = name

bpy.ops.object.select_all(action='DESELECT')
arm.select_set(True), body.select_set(True)
bpy.context.view_layer.objects.active = arm
bpy.ops.export_scene.fbx(
    filepath=a.target, use_selection=True, object_types={'ARMATURE', 'MESH'},
    add_leaf_bones=False, bake_anim=False, apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
    axis_forward='-Z', axis_up='Y', path_mode='STRIP', embed_textures=False, mesh_smooth_type='FACE',
    use_armature_deform_only=False, primary_bone_axis='Y', secondary_bone_axis='X')
