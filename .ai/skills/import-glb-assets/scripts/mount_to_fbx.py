"""Blender: turns an animated animal GLB with a saddle into one FBX for a Unity Generic rig, and its PBR textures.

  Blender -b --factory-startup -P mount_to_fbx.py -- IN.glb OUTDIR NAME --lod0 MESH,MESH --lod1 ... --lod2 ...
          [--gaits DONOR.glb:walk=02_Walk,...] [--parts body,mane,saddle] [--clips idle,walk,trot] [--saddle FORWARD,UP] [--shift BONE,BONE=FORWARD,UP] [--stiff saddle=BONE,BONE] [--fit MESH,MESH [--girth FORWARD,WIDTH]] [--texture 2048] [--sheet DIR]

The GLB must keep its animations and have PNG textures: glb_to_png_textures.py --keep-animations.

- The skeleton is built anew in metres: hierarchy and motion as in the source, scale 1 on
  every bone, whatever scales and empty nodes the source has above it. The first of --clips is the one
  it stands in: its first frame becomes the rest pose. Bones that hold no skin and
  lead to none are left out.
- socket_* nodes (saddle seat, stirrups, camera) become bones without skin, so they move with the back.
- Every level of detail becomes one mesh NAME_LOD0, NAME_LOD1, ...; mesh names match by whole name.
- Every clip becomes a take of the same name, 30 frames a second. Clips not in --clips are left out.
- --gaits puts clips of another four-legged animal on this skeleton, in place of its own of that name.
- --fall CLIP makes that fall end on the ground: lowest point at 0 in every frame and, with --gaits,
  rolled fully onto its side with legs, neck and tail let down.
- --fit wraps a harness onto the back of an animal it was not modelled for (saddle_fit.py): name its mesh in
  every level of detail. --fit-gap is how far off the skin flaps and straps lie, --fit-pad how far the seat rides on its pad, --fit-hang how much of its lowest part
  (stirrups) stays in one piece, --girth FORWARD,WIDTH adds a girth round the belly, FORWARD metres ahead of
  the seat. The rider's seat and camera move with the saddle. Use it instead of --cling.
- --parts names the materials in the order printed; each gets NAME_<part>_BaseColor.png (alpha kept),
  _MetallicSmoothness.png and _Normal.png when the source has them. A part without a texture whose
  mesh has vertex colours gets a palette texture made from them.

Prints sizes, sockets and how far the root travels in each clip (all should stay in place).
--sheet DIR renders NAME.png there: the side view of every clip at five moments.
"""
import argparse
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector

p = argparse.ArgumentParser()
p.add_argument('src'), p.add_argument('out'), p.add_argument('name')
for i in range(3):
    p.add_argument(f'--lod{i}', required=i == 0, default='')
p.add_argument('--parts', default='body')
p.add_argument('--clips', default='')
p.add_argument('--saddle', default='0,0', help='FORWARD,UP in metres: where the rider really sits, from the source\'s own socket_saddle_seat')
p.add_argument('--shift', nargs='*', default=[], metavar='BONE,BONE=FORWARD,UP', help='move the skin these bones carry, in metres (a tail that floats behind the body)')
p.add_argument('--stiff', action='append', default=[], help='PART=BONE,BONE: this part follows only these bones, for a saddle that the shoulders pull out of shape')
p.add_argument('--gaits', default='', help='DONOR.glb:idle=THEIR_CLIP,walk=...: clips taken from another animal (four_leg_gaits.py)')
p.add_argument('--supple', type=float, default=0.5, help='share of the donor\'s bending back to keep with --gaits')
p.add_argument('--cling', default='', help='MESH,MESH: harness that follows the skin beside it away from the seat, so straps neither float nor sink in')
p.add_argument('--fit', default='', help='MESH,MESH: harness to wrap onto this back (saddle_fit.py)')
p.add_argument('--fit-gap', type=float, default=0.012)
p.add_argument('--fit-pad', type=float, default=0.03, help='with --fit: how far off the skin the saddle\'s seat rides, on a pad')
p.add_argument('--fit-hang', type=float, default=0.17)
p.add_argument('--girth', default='', help='FORWARD,WIDTH in metres: with --fit, a girth round the belly')
p.add_argument('--fall', default='', help='the clip it dies in: brought down onto the ground, whatever its height in the source')
p.add_argument('--texture', type=int, default=2048)
p.add_argument('--sheet')
a = p.parse_args(sys.argv[sys.argv.index('--') + 1:])
os.makedirs(a.out, exist_ok=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.scene.render.fps = 30
bpy.ops.import_scene.gltf(filepath=a.src)
scene = bpy.context.scene
src = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
clips = {x.name: x for x in bpy.data.actions}
wanted = a.clips.split(',') if a.clips else sorted(clips)


def play(o, action):
    o.animation_data_create()
    o.animation_data.action = action
    # One action can hold tracks for several objects: take the one that moves bones.
    for slot in action.slots:
        bag = next((b for layer in action.layers for strip in layer.strips for b in strip.channelbags if b.slot == slot), None)
        if bag and any(c.data_path.startswith('pose.bones') for c in bag.fcurves):
            o.animation_data.action_slot = slot


# The new rest pose is how it stands in the first frame of its first clip: a source's own rest pose
# may lie on its side, in another size, or halfway through a step.
play(src, clips[wanted[0]])
scene.frame_set(int(clips[wanted[0]].frame_range[0]))
bpy.context.view_layer.update()

# ---- skeleton in metres
# The origin goes on the ground under the saddle.
seat = next((o.matrix_world.translation.copy() for o in bpy.data.objects if o.name == 'socket_saddle_seat'), None)
if seat is None:
    seat = (src.matrix_world @ src.pose.bones['socket_saddle_seat'].matrix).translation
lods = []
for i in range(3):
    names = [n for n in getattr(a, f'lod{i}').split(',') if n]
    found = [next(o for o in bpy.data.objects if o.type == 'MESH' and o.name == n) for n in names]
    if found:
        lods.append(found)
used = set()
for o in sum(lods, []):
    index = {g.index: g.name for g in o.vertex_groups}
    for v in o.data.vertices:
        used |= {index[g.group] for g in v.groups if g.weight > 1e-4}


def face_outwards(name, mesh):
    """Some sources are inside out and drawn two-sided; an engine that skips back faces then shows the far
    side's inner wall. A closed body has its volume to tell by; loose sheets (hair, straps) are left alone."""
    mesh.calc_loop_triangles()
    at = np.array([v.co for v in mesh.vertices])
    p = at[np.array([t.vertices for t in mesh.loop_triangles])]
    volume = np.einsum('ij,ij->i', p[:, 0], np.cross(p[:, 1], p[:, 2])).sum() / 6
    if volume < -0.2 * np.prod(np.ptp(at, axis=0)) * 0.5 ** 3:
        mesh.flip_normals()
        print(f'MOUNT   {name} was inside out: turned its faces')
    shade = np.array([c.vector for c in mesh.corner_normals])
    face = np.repeat([f.normal for f in mesh.polygons], [f.loop_total for f in mesh.polygons], axis=0)
    if np.einsum('ij,ij->i', shade, face).mean() < 0:
        mesh.normals_split_custom_set((-shade).tolist())
        print(f'MOUNT   {name}: shading normals turned to match')


graph = bpy.context.evaluated_depsgraph_get()
standing = {}
lowest = math.inf
for o in sum(lods, []):
    seen = o.evaluated_get(graph)
    standing[o.name] = bpy.data.meshes.new_from_object(seen, preserve_all_data_layers=True, depsgraph=graph)
    standing[o.name].transform(o.matrix_world)
    face_outwards(o.name, standing[o.name])
    lowest = min(lowest, min(v.co.z for v in standing[o.name].vertices))
for rule in a.shift:
    names, by = rule.split('=')
    by = [float(x) for x in by.split(',')]
    for o in sum(lods, []):
        index = {g.index: g.name for g in o.vertex_groups}
        for v, w in zip(standing[o.name].vertices, o.data.vertices):
            top = max(w.groups, key=lambda g: g.weight, default=None)
            if top and index[top.group] in names.split(','):
                v.co += Vector((0, -by[0], by[1]))
nudge = [float(x) for x in a.saddle.split(',')]
seat.y -= nudge[0]  # its nose is along -Y
shift = Matrix.Translation((-seat.x, -seat.y, -lowest))
for mesh in standing.values():
    mesh.transform(shift)
sockets = {o.name: (shift @ o.matrix_world, o.parent_bone) for o in bpy.data.objects if o.name.startswith('socket_')}
if 'socket_saddle_seat' in sockets:
    at, parent = sockets['socket_saddle_seat']
    sockets['socket_saddle_seat'] = (Matrix.Translation((0, -nudge[0], nudge[1])) @ at, parent)
if a.fit:
    sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
    from saddle_fit import fit
    at_y, width = (float(x) for x in a.girth.split(',')) if a.girth else (None, 0)
    side, up = fit(lods, standing, a.fit.split(','), a.fit_gap, a.fit_pad, a.fit_hang, at_y, width, sockets['socket_saddle_seat'][0].translation)
    for name in ('socket_saddle_seat', 'socket_camera'):
        if name in sockets:
            at, parent = sockets[name]
            sockets[name] = (Matrix.Translation((side, 0, up)) @ at, parent)
    for o in sum(lods, []):
        index = {g.index: g.name for g in o.vertex_groups}
        used |= {index[g.group] for v in o.data.vertices for g in v.groups if g.weight > 1e-4}
keep = set()
for b in src.data.bones:
    if b.name in used or b.name.startswith('socket_') or any(parent == b.name for _, parent in sockets.values()):
        while b:
            keep.add(b.name)
            b = b.parent


def rigid(m):
    """The same place and turn without the scale."""
    at, turn, _ = m.decompose()
    return Matrix.Translation(at) @ turn.to_matrix().to_4x4()


rest_world = {b.name: shift @ src.matrix_world @ b.matrix for b in src.pose.bones}
rest = {n: rigid(m) for n, m in rest_world.items() if n in keep}
arm = bpy.data.objects.new('Rig', bpy.data.armatures.new('Rig'))
scene.collection.objects.link(arm)
bpy.context.view_layer.objects.active = arm
bpy.ops.object.mode_set(mode='EDIT')
order = [b for b in src.data.bones if b.name in keep]
for b in order:
    e = arm.data.edit_bones.new(b.name)
    e.head, e.tail = (0, 0, 0), (0, .1, 0)
    e.matrix = rest[b.name]
    kids = [(rest[c.name].translation - rest[b.name].translation).length for c in b.children if c.name in keep]
    e.length = max(.03, max(kids, default=.08))
    up = b.parent
    if up:
        e.parent = arm.data.edit_bones[up.name]
for name, (at, parent) in sockets.items():
    e = arm.data.edit_bones.new(name)
    e.head, e.tail = (0, 0, 0), (0, .1, 0)
    e.matrix = Matrix.Translation(at.translation)
    e.length = .05
    e.parent = arm.data.edit_bones[parent]
bpy.ops.object.mode_set(mode='OBJECT')
new_rest = {b.name: b.matrix_local.copy() for b in arm.data.bones}
print('MOUNT bones', len(arm.data.bones), 'of', len(src.data.bones), 'root', [b.name for b in arm.data.bones if not b.parent])

# ---- the clips, frame by frame
gaits, theirs = None, {}
if a.gaits:
    sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
    from four_leg_gaits import Gaits
    donor, names = a.gaits.rsplit(':', 1)
    theirs = dict(x.split('=') for x in names.split(','))
    gaits = Gaits(donor, theirs, play, a.supple)
parents_first = [b.name for b in arm.data.bones if b.name in rest]
parents_first.sort(key=lambda n: len(arm.data.bones[n].parent_recursive))
new_actions = {}
if gaits:
    gaits.fit({n: rest[n] for n in parents_first}, {n: arm.data.bones[n].parent.name if arm.data.bones[n].parent else None for n in parents_first})
for name in wanted:
    if name in theirs:
        first, last = 0, gaits.length[name]
        print(f'MOUNT clip {name}: made for {gaits.speed(name):.2f} m/s')
    else:
        clip = clips[name]
        play(src, clip)
        first, last = (int(round(f)) for f in clip.frame_range)
    out = bpy.data.actions.new(name)
    arm.animation_data_create()
    arm.animation_data.action = out
    travel = []
    before = {}
    for f in range(first, last + 1):
        if name in theirs:
            carried = gaits.pose(name, f)
        else:
            scene.frame_set(f)
        for n in parents_first:
            if name in theirs:
                moved = carried[n]
            else:
                moved = shift @ src.matrix_world @ src.pose.bones[n].matrix @ rest_world[n].inverted()
            m = rigid(moved @ rest[n])
            bone = arm.data.bones[n]
            if bone.parent:
                # Local to the parent as it stands now, against the same in the rest pose.
                up = arm.data.bones[n].parent.name
                local = (new_rest[up].inverted() @ new_rest[n]).inverted() @ (before[(f, up)].inverted() @ m)
            else:
                local = new_rest[n].inverted() @ m
            before[(f, n)] = m
            pose = arm.pose.bones[n]
            pose.rotation_mode = 'QUATERNION'
            at, turn, _ = local.decompose()
            if pose.rotation_quaternion.dot(turn) < 0:
                turn.negate()
            pose.location, pose.rotation_quaternion = at, turn
            pose.keyframe_insert('location', frame=f - first)
            pose.keyframe_insert('rotation_quaternion', frame=f - first)
        root = parents_first[0]
        travel.append(before[(f, root)].translation.copy())
    out.use_fake_user = True
    new_actions[name] = (out, last - first)
    go = travel[-1] - travel[0]
    print(f'MOUNT clip {name}: {(last - first) / 30:.2f} s, root ends {go.x:+.2f} {go.y:+.2f} {go.z:+.2f} from its start')

if gaits:
    print(f'MOUNT gaits: paws at most {max(gaits.misses) * 100:.1f} cm from where they should be')

# ---- meshes
arm.data.pose_position = 'REST'
bpy.context.view_layer.update()
joined = []


def cling(harness, body):
    """Up to 0.3 m before and behind the seat the harness keeps its own weights (saddle, girth, stirrups);
    beyond 0.6 m, at the chest and the croup, it takes those of the skin next to it."""
    from mathutils.kdtree import KDTree
    skin = body.data.vertices
    tree = KDTree(len(skin))
    for v in skin:
        tree.insert(v.co, v.index)
    tree.balance()
    names = {g.index: g.name for g in body.vertex_groups}
    top = (sockets['socket_saddle_seat'][0].translation if 'socket_saddle_seat' in sockets else new_rest['socket_saddle_seat'].translation)
    own = {g.index: g.name for g in harness.vertex_groups}
    for v in harness.data.vertices:
        t = min(1, max(0, (abs(v.co.y - top.y) - 0.3) / 0.3))
        if t == 0:
            continue
        mix = {own[g.group]: g.weight * (1 - t) for g in v.groups}
        near = tree.find_n(v.co, 24)
        share = [1 / (d + 0.04) for _, _, d in near]
        for (_, at, _), k in zip(near, share):
            for g in body.data.vertices[at].groups:
                mix[names[g.group]] = mix.get(names[g.group], 0) + g.weight * k / sum(share) * t
        best = sorted(mix.items(), key=lambda x: -x[1])[:4]
        for g in [g.group for g in v.groups]:
            harness.vertex_groups[g].remove([v.index])
        for n, x in best:
            (harness.vertex_groups.get(n) or harness.vertex_groups.new(name=n)).add([v.index], x / sum(y for _, y in best), 'REPLACE')


for i, parts in enumerate(lods):
    copies = []
    for o in parts:
        o.parent = None
        o.modifiers.clear()
        o.data = standing[o.name]
        o.matrix_world = Matrix()
        copies.append(o)
    for o in parts:
        if o.name in a.cling.split(','):
            cling(o, next(q for q in parts if q.name not in a.cling.split(',')))
    bpy.ops.object.select_all(action='DESELECT')
    for o in copies:
        o.hide_set(False)
        o.select_set(True)
    bpy.context.view_layer.objects.active = copies[0]
    if len(copies) > 1:
        bpy.ops.object.join()
    o = bpy.context.view_layer.objects.active
    o.name = o.data.name = f'{a.name}_LOD{i}'
    o.parent = arm
    o.modifiers.new('Armature', 'ARMATURE').object = arm
    for g in list(o.vertex_groups):
        if g.name not in arm.data.bones:
            o.vertex_groups.remove(g)
    joined.append(o)
for o in list(bpy.data.objects):
    if o not in joined and o is not arm:
        bpy.data.objects.remove(o, do_unlink=True)



def fall(action, length):
    """A clip made for another build lies in the air or in the ground on this one, stiff as a toy."""
    play(arm, action)
    skin = joined[-1]
    names = {g.index: g.name for g in skin.vertex_groups}
    top = [names[max(v.groups, key=lambda g: g.weight).group] for v in skin.data.vertices]
    root = arm.pose.bones[parents_first[0]]
    down = Vector((0, 0, -1))

    def shape():
        bpy.context.view_layer.update()
        seen = skin.evaluated_get(bpy.context.evaluated_depsgraph_get())
        at = np.empty(len(seen.data.vertices) * 3, np.float32)
        seen.data.vertices.foreach_get('co', at)
        return at.reshape(-1, 3)

    def turn(bone, by, pivot):
        bone.matrix = Matrix.Translation(pivot) @ by.to_4x4() @ Matrix.Translation(-pivot) @ bone.matrix
        bpy.context.view_layer.update()

    def roll():
        up = (root.matrix @ new_rest[root.name].inverted()).to_3x3() @ Vector((0, 0, 1))
        return math.atan2(up.x, up.z)

    limbs = []
    if gaits:
        starts = [(c[0], 'leg') for c, _ in gaits.legs.values()]
        starts += [(min(chain, key=lambda n: len(arm.data.bones[n].parent_recursive)), kind) for chain, kind in ((gaits.neck, 'neck'), (gaits.tail, 'tail')) if chain]
        for start, kind in starts:
            below = {start} | {b.name for b in arm.data.bones[start].children_recursive}
            own = np.array([n in below for n in top])
            off = np.linalg.norm(np.array([v.co for v in skin.data.vertices]) - np.array(new_rest[start].translation), axis=1)
            limbs.append((arm.pose.bones[start], kind, own, own & (off > .75 * off[own].max())))
    scene.frame_set(length)
    end = roll()
    for f in range(length + 1):
        scene.frame_set(f)
        moved = {root}
        if gaits:
            now = roll()
            turn(root, Matrix.Rotation(now * (math.radians(88) / abs(end) - 1), 3, 'Y'), root.matrix.translation.copy())
            t = min(1, max(0, (abs(now / end) - .55) / .45))
            t = t * t * (3 - 2 * t)
            at = shape()
            ground = at[~np.any([own for _, _, own, _ in limbs], axis=0)][:, 2].min()
            legs = sorted((b for b, kind, _, _ in limbs if kind == 'leg'), key=lambda b: b.matrix.translation.z)
            for bone, kind, _, end_of_it in limbs:
                pivot = bone.matrix.translation.copy()
                tip = Vector(at[end_of_it][at[end_of_it][:, 2].argmin()].tolist())
                upper = kind == 'leg' and bone in legs[2:]
                flat = Vector((tip.x - pivot.x, tip.y - pivot.y, 0))
                if t == 0 or flat.length < .05:
                    continue
                drop = math.atan2(tip.z - ground - (.12 if upper else .01), flat.length)
                angle = min(math.radians(38 if kind == 'leg' else 24), max(0, drop)) * t
                turn(bone, Matrix.Rotation(angle, 3, flat.cross(down).normalized()), pivot)
                if kind == 'leg' and not upper:  # so the pairs don't lie one exactly on the other
                    turn(bone, Matrix.Rotation(math.radians(11) * t * (1 if pivot.y > root.matrix.translation.y else -1) * (1 if end > 0 else -1), 3, 'Z'), pivot)
                moved.add(bone)
        low = float(shape()[:, 2].min())
        root.matrix = Matrix.Translation((0, 0, -low)) @ root.matrix
        for bone in moved:
            bone.keyframe_insert('location', frame=f)
            bone.keyframe_insert('rotation_quaternion', frame=f)
        if f in (0, length // 2, length):
            print(f'MOUNT fall, frame {f}: moved {-low:+.2f} m to meet the ground')


if a.fall:
    arm.data.pose_position = 'POSE'
    fall(*new_actions[a.fall])
    arm.data.pose_position = 'REST'
    bpy.context.view_layer.update()
points = np.array([v.co for v in joined[0].data.vertices])
low, high = points.min(0), points.max(0)


# ---- textures
def image_of(socket):
    seen, todo = set(), [l.from_node for l in socket.links]
    while todo:
        n = todo.pop()
        if n in seen:
            continue
        seen.add(n)
        if n.type == 'TEX_IMAGE' and n.image:
            return n.image
        todo += [l.from_node for i in n.inputs for l in i.links]
    return None


def save(rgba, path, size):
    h, w = rgba.shape[:2]
    while max(h, w) > size:  # halves: a plain average of four
        rgba = rgba[:h // 2 * 2, :w // 2 * 2].reshape(h // 2, 2, w // 2, 2, 4).mean((1, 3))
        h, w = rgba.shape[:2]
    out = bpy.data.images.new('out', w, h, alpha=True)
    out.colorspace_settings.name = 'Non-Color'
    out.alpha_mode = 'CHANNEL_PACKED'
    out.pixels.foreach_set(rgba.astype(np.float32).ravel())
    out.filepath_raw, out.file_format = path, 'PNG'
    out.save()
    print('MOUNT   wrote', os.path.basename(path), w, h)


def pixels(image):
    image.colorspace_settings.name = 'Non-Color'
    image.alpha_mode = 'CHANNEL_PACKED'
    return np.array(image.pixels[:], np.float32).reshape(image.size[1], image.size[0], 4)


names = a.parts.split(',')
done, palette = {}, {}


def srgb(c):
    return c * 12.92 if c <= .0031308 else 1.055 * c ** (1 / 2.4) - .055


for o in joined:
    slots = []
    for m in o.data.materials:
        if m.name not in done:
            part = names[len(done)] if len(done) < len(names) else f'part{len(done)}'
            done[m.name] = part
            b = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
            base, metal, normal = (image_of(b.inputs[k]) for k in ('Base Color', 'Metallic', 'Normal'))
            rough = image_of(b.inputs['Roughness'])
            size = a.texture if 'lod' not in part else a.texture // 2
            stem = os.path.join(a.out, f'{a.name}_{part}_')
            print(f'MOUNT  part {part}: {m.name}, base {base and base.name}, rough {b.inputs["Roughness"].default_value:.2f}, '
                  f'metal {b.inputs["Metallic"].default_value:.2f}, colour {tuple(round(c, 3) for c in b.inputs["Base Color"].default_value)}, '
                  f'vertex colours {[c.name for c in o.data.color_attributes]}')
            if base:
                save(pixels(base), stem + 'BaseColor.png', size)
            elif o.data.color_attributes:
                palette[m.name] = {}
            if metal or rough:
                mr = pixels(metal or rough)
                both = np.ones_like(mr)
                both[..., 0] = both[..., 1] = both[..., 2] = mr[..., 2] if metal else 0
                both[..., 3] = 1 - mr[..., 1]
                save(both, stem + 'MetallicSmoothness.png', min(1024, size))
            if normal:
                save(pixels(normal), stem + 'Normal.png', min(1024, size) if size < 2048 else 2048)
        slots.append(done[m.name])
    for k, m in enumerate(o.data.materials):
        if m.name in palette:  # its colours are on the mesh: each gets a tile of a little texture
            tile, uv, colour = palette[m.name], o.data.uv_layers.active, o.data.color_attributes[0]
            for face in o.data.polygons:
                if face.material_index == k:
                    for loop in face.loop_indices:
                        at = loop if colour.domain == 'CORNER' else o.data.loops[loop].vertex_index
                        c = tuple(round(x, 2) for x in colour.data[at].color[:3])
                        uv.data[loop].uv = ((min(tile.setdefault(c, len(tile)), 7) + .5) / 8, .5)
    for rule in a.stiff:
        part, bones = rule.split('=')
        bones = bones.split(',')
        faces = [f for f in o.data.polygons if done[o.data.materials[f.material_index].name] == part]
        allowed = {o.vertex_groups[b].index for b in bones if b in o.vertex_groups}
        for i in {v for f in faces for v in f.vertices}:
            groups = {g.group: g.weight for g in o.data.vertices[i].groups}
            whole = sum(w for g, w in groups.items() if g in allowed)
            for g, w in groups.items():
                if g not in allowed:
                    o.vertex_groups[g].remove([i])
                elif whole > .05:
                    o.vertex_groups[g].add([i], w / whole, 'REPLACE')
            if whole <= .05:
                o.vertex_groups[bones[0]].add([i], 1, 'REPLACE')
    print(f'MOUNT {o.name}: {sum(len(q.vertices) - 2 for q in o.data.polygons)} tris, materials in order: {", ".join(slots)}')

for name, tile in palette.items():
    row = np.ones((4, 32, 4), np.float32)
    for c, at in list(tile.items())[:8]:
        row[:, at * 4:at * 4 + 4, :3] = [srgb(x) for x in c]
    save(row, os.path.join(a.out, f'{a.name}_{done[name]}_BaseColor.png'), 32)
print(f'MOUNT {a.name}: size {high[0] - low[0]:.2f} x {high[1] - low[1]:.2f} x {high[2] - low[2]:.2f} m, lowest {low[2]:.3f}')
for b in arm.data.bones:
    if b.name.startswith('socket_'):
        print('MOUNT  ', b.name, [round(c, 3) for c in b.head_local], 'on', b.parent.name)

# ---- a look at it
if a.sheet:
    os.makedirs(a.sheet, exist_ok=True)
    scene.render.engine = 'BLENDER_EEVEE'
    scene.render.resolution_x, scene.render.resolution_y = 360, 300
    scene.world = bpy.data.worlds.new('w')
    scene.world.use_nodes = True
    scene.world.node_tree.nodes['Background'].inputs[0].default_value = (.55, .6, .65, 1)
    scene.view_settings.view_transform = 'Standard'
    sun = bpy.data.objects.new('sun', bpy.data.lights.new('sun', 'SUN'))
    sun.data.energy, sun.rotation_euler = 3, (.7, .5, .5)
    camera = bpy.data.objects.new('cam', bpy.data.cameras.new('cam'))
    for o in (sun, camera):
        scene.collection.objects.link(o)
    scene.camera = camera
    camera.data.type = 'ORTHO'
    long = max(high[1] - low[1], high[2] - low[2])
    camera.data.ortho_scale = long * 1.35
    arm.data.pose_position = 'POSE'
    for o in joined[1:]:
        o.hide_render = True
    middle = Vector((low + high) / 2)
    rows = []
    for name, (action, length) in new_actions.items():
        play(arm, action)
        row = []
        for k in range(6):
            scene.frame_set(int(round(length * min(k, 4) / 4)) if k < 5 else length // 2)
            way = Vector((1, 0, 0)) if k < 5 else Vector((.6, -1, .4)).normalized()
            camera.location = middle + way * 10
            camera.rotation_euler = way.to_track_quat('Z', 'Y').to_euler()
            scene.render.filepath = os.path.join(a.sheet, f'{a.name}_{name}_{k}.png')
            bpy.ops.render.render(write_still=True)
            image = bpy.data.images.load(scene.render.filepath)
            row.append(np.array(image.pixels[:], np.float32).reshape(300, 360, 4))
            os.remove(scene.render.filepath)
        rows.append(np.concatenate(row, 1))
    sheet = np.concatenate(rows[::-1], 0)
    image = bpy.data.images.new('sheet', sheet.shape[1], sheet.shape[0])
    image.pixels.foreach_set(sheet.ravel())
    image.filepath_raw, image.file_format = os.path.join(a.sheet, a.name + '.png'), 'PNG'
    image.save()
    print('MOUNT sheet rows, top to bottom:', ', '.join(new_actions))
    scene.collection.objects.unlink(sun), scene.collection.objects.unlink(camera)
    for o in joined:
        o.hide_render = False

# ---- export
for x in list(bpy.data.actions):
    if x not in [y for y, _ in new_actions.values()]:
        bpy.data.actions.remove(x)
for name, (action, _) in new_actions.items():
    action.name = name
arm.data.pose_position = 'POSE'
play(arm, next(iter(new_actions.values()))[0])  # the pose the file opens in: standing
scene.frame_set(0)
bpy.ops.object.select_all(action='DESELECT')
for o in [arm] + joined:
    o.hide_set(False)
    o.select_set(True)
bpy.ops.export_scene.fbx(
    filepath=os.path.join(a.out, a.name + '.fbx'), use_selection=True, object_types={'ARMATURE', 'MESH'},
    add_leaf_bones=False, bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
    bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0, apply_unit_scale=True,
    apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', path_mode='STRIP', embed_textures=False,
    mesh_smooth_type='FACE', use_armature_deform_only=False, primary_bone_axis='Y', secondary_bone_axis='X')
print('MOUNT done', a.name)
