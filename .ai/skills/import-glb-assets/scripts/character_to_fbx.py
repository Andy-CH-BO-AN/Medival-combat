"""Blender: turns a skinned character GLB into one FBX and its PBR textures for a Unity Humanoid.

  Blender -b --factory-startup -P character_to_fbx.py -- IN.glb OUTDIR NAME [--head 1.58] [--arm 0.5] [--forearm 0.48] [--drop MESH] [--tuck-sleeves] [--sheet DIR]

The GLB must have PNG or JPEG textures (run glb_to_png_textures.py first for KTX2).

- Animations are dropped: only the model is taken over (clips often come under other licences).
- Meshes whose name contains a --drop word are left out (props, meshes of another author).
- Bones get one set of names (hips, spine, chest, upper_chest, neck, head, clavicle_l, upper_arm_l,
  lower_arm_l, hand_l, thumb_01_l ... pinky_03_l, upper_leg_l, lower_leg_l, foot_l, toe_l and _r),
  whether they were called mixamorig:LeftArm, Thumb.01.L or that already. Others keep their names.
- A rig without finger bones gets them from the shape of its hands (finger_rig.py).
- All meshes become one with one material. Materials that share a texture share a tile of the atlas;
  a plain colour gets a small tile of its own.

Writes NAME.fbx, NAME_BaseColor.png (2048), NAME_MetallicSmoothness.png (1024) and, if the source has
one, NAME_Normal.png (1024, OpenGL). Prints what is there and what is missing (fingers, toes).
--sheet DIR also renders NAME.png there: front, side, back, face, both hands, and both hands with the
fingers bent, which shows wrong weights at once.
"""
import argparse
import math
import os
import re
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from finger_rig import add_fingers  # noqa: E402

p = argparse.ArgumentParser()
p.add_argument('src'), p.add_argument('out'), p.add_argument('name')
p.add_argument('--head', type=float, help='scale so that the head joint is this high, metres: helmets and hair do not count')
p.add_argument('--drop', action='append', default=[])
p.add_argument('--arm', type=float, help='lengthen the arms to this, shoulder to wrist, metres (after --head): short ones cannot reach two-handed grips')
p.add_argument('--forearm', type=float, help='share of the arm that is forearm, 0.45-0.52 for a person: an elbow joint rigged in the wrong place breaks two-handed poses')
p.add_argument('--tuck-sleeves', action='store_true', help='arms that are closed pieces of their own, hidden under a cloak: hold their upper ends to the chest')
p.add_argument('--quadrants', nargs=3, metavar='MATERIAL', help='atlas for up to 7 textures: these three get a quarter each, the others share the last one')
p.add_argument('--cutout', nargs='*', default=[], metavar='MATERIAL', help='hair and beards cut out by their alpha: kept in the base colour, the rest is solid')
p.add_argument('--sheet')
a = p.parse_args(sys.argv[sys.argv.index('--') + 1:])
os.makedirs(a.out, exist_ok=True)
TUCKED = .4  # --tuck-sleeves: this much of the upper arm, from the shoulder

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=a.src)
for action in list(bpy.data.actions):
    bpy.data.actions.remove(action)
arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
arm.animation_data_clear()
for bone in arm.pose.bones:
    bone.matrix_basis = Matrix()
for o in list(bpy.data.objects):  # the importer's bone shapes, and what was asked for
    if o.type == 'MESH' and (not o.vertex_groups or any(d in o.name for d in a.drop)):
        print('CHAR  left out', o.name)
        bpy.data.objects.remove(o, do_unlink=True)

# ---- bone names
MIXAMO = {'Hips': 'hips', 'Spine': 'spine', 'Spine1': 'chest', 'Spine2': 'upper_chest', 'Neck': 'neck', 'Head': 'head',
          'Shoulder': 'clavicle', 'Arm': 'upper_arm', 'ForeArm': 'lower_arm', 'Hand': 'hand',
          'UpLeg': 'upper_leg', 'Leg': 'lower_leg', 'Foot': 'foot', 'ToeBase': 'toe'}


def bone_name(name):
    if name.startswith('mixamorig'):  # Sketchfab numbers every node: mixamorig:LeftArm_08
        name = re.sub(r'_0\d*$', '', name)
    m = re.fullmatch(r'mixamorig\d*:(Left|Right)?(\w+)', name)
    if m:
        side = {'Left': '_l', 'Right': '_r', None: ''}[m[1]]
        finger = re.fullmatch(r'Hand(Thumb|Index|Middle|Ring|Pinky)([1-4])', m[2])
        if finger:
            return f'{finger[1].lower()}_0{finger[2]}{side}'
        return MIXAMO[m[2]] + side if m[2] in MIXAMO else name
    m = re.fullmatch(r'(Thumb|Index|Middle|Ring|Little|Pinky)\.(0[1-4])\.([LR])', name)
    if m:
        return f"{m[1].lower().replace('little', 'pinky')}_{m[2]}_{m[3].lower()}"
    return name


for bone in arm.data.bones:  # renames the vertex groups with it
    bone.name = bone_name(bone.name)
names = {b.name for b in arm.data.bones}
fingers = [f'{f}_0{j}_{s}' for f in ('thumb', 'index', 'middle', 'ring', 'pinky') for j in (1, 2, 3) for s in 'lr']
wanted = ['hips', 'spine', 'chest', 'upper_chest', 'neck', 'head'] + [
    f'{b}_{s}' for b in ('clavicle', 'upper_arm', 'lower_arm', 'hand', 'upper_leg', 'lower_leg', 'foot', 'toe') for s in 'lr']
missing = [b for b in wanted if b not in names] + (['all fingers'] if not set(fingers) & names else [f for f in fingers if f not in names])

# ---- one mesh, one material
meshes = [o for o in bpy.data.objects if o.type == 'MESH']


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


def pixels(image):
    """As stored: colours are not converted, so they are written back as they were."""
    image.colorspace_settings.name = 'Non-Color'
    return np.array(image.pixels[:], np.float32).reshape(image.size[1], image.size[0], 4)


def srgb(c):
    return c * 12.92 if c <= .0031308 else 1.055 * c ** (1 / 2.4) - .055


tiles, tile_of = [], {}
for m in {m for o in meshes for m in o.data.materials}:
    b = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
    base, metal, normal = (image_of(b.inputs[k]) for k in ('Base Color', 'Metallic', 'Normal'))
    mr = [1.0, b.inputs['Roughness'].default_value, b.inputs['Metallic'].default_value, 1.0]
    colour = [srgb(c) for c in b.inputs['Base Color'].default_value[:3]] + [1.0]
    key = base.name if base else m.name
    if m.name in a.cutout:
        key += ' cut out'
    same = next((t for t in tiles if t['key'] == key), None)
    if same is None:
        same = dict(key=key, name=m.name, cut=m.name in a.cutout, base=base, metal=metal, normal=normal, mr=mr, colour=colour, plain=base is None)
        tiles.append(same)
    elif metal and not same['metal']:
        same['metal'], same['normal'] = metal, same['normal'] or normal
    tile_of[m.name] = same
# The largest texture keeps the whole width; the others go in quarter tiles along the bottom.
tiles.sort(key=lambda t: -(t['base'].size[0] if t['base'] else 0))
SIZE = 2048
if a.quadrants:
    tiles.sort(key=lambda t: a.quadrants.index(t['name']) if t['name'] in a.quadrants else 9)
    if len(tiles) > 7:
        sys.exit(f'{len(tiles)} different textures: more than this atlas holds')
    half, quarter = SIZE // 2, SIZE // 4
    for i, t in enumerate(tiles):
        t['rect'] = [(0, half, half, half), (half, half, half, half), (0, 0, half, half)][i] if i < 3 else (
            half + (i - 3) % 2 * quarter, (i - 3) // 2 * quarter, quarter, quarter)
elif len(tiles) == 1:
    tiles[0]['rect'] = (0, 0, SIZE, SIZE)
else:
    strip = SIZE // 4
    if len(tiles) > 5:
        sys.exit(f'{len(tiles)} different textures: more than this atlas holds')
    tiles[0]['rect'] = (0, strip, SIZE, SIZE - strip)
    for i, t in enumerate(tiles[1:]):
        t['rect'] = (i * strip, 0, strip, strip)


def resized(px, w, h):
    if px.shape[:2] == (h, w):
        return px
    image = bpy.data.images.new('scaled', px.shape[1], px.shape[0], alpha=True)
    image.colorspace_settings.name = 'Non-Color'
    image.pixels = px.ravel().tolist()
    image.scale(w, h)
    return np.array(image.pixels[:], np.float32).reshape(h, w, 4)


def sheet(pick, plain, scale):
    out = np.zeros((SIZE // scale, SIZE // scale, 4), np.float32)
    for t in tiles:
        x, y, w, h = (v // scale for v in t['rect'])
        image = pick(t)
        out[y:y + h, x:x + w] = resized(pixels(image), w, h) if image else np.array(plain(t), np.float32)
    return out


def save(px, suffix):
    image = bpy.data.images.new('out', px.shape[1], px.shape[0], alpha=True)
    image.colorspace_settings.name = 'Non-Color'
    image.pixels = px.ravel().tolist()
    image.filepath_raw = os.path.join(a.out, a.name + suffix)
    image.file_format = 'PNG'
    image.save()
    return image


base = sheet(lambda t: t['base'], lambda t: t['colour'], 1)
for t in tiles:
    x, y, w, h = t['rect']
    if not t['cut']:
        base[y:y + h, x:x + w, 3] = 1.0
base_image = save(base, '_BaseColor.png')
mr = sheet(lambda t: t['metal'], lambda t: t['mr'], 2)
ms = np.repeat(mr[..., 2:3], 4, 2)
ms[..., 3] = 1.0 - mr[..., 1]
save(ms, '_MetallicSmoothness.png')
if any(t['normal'] for t in tiles):
    normal = sheet(lambda t: t['normal'], lambda t: (.5, .5, 1., 1.), 2)
    normal[..., 3] = 1.0
    save(normal, '_Normal.png')

for o in meshes:
    if not o.data.uv_layers:  # plain colours need none
        o.data.uv_layers.new(name='UVMap')
if len(tiles) > 1:
    for o in meshes:
        uv = o.data.uv_layers.active.data
        for poly in o.data.polygons:
            t = tile_of[o.data.materials[poly.material_index].name]
            x, y, w, h = (v / SIZE for v in t['rect'])
            corner = [uv[i].uv.copy() for i in poly.loop_indices]
            if t['plain']:
                corner = [Vector((.5, .5))] * len(corner)
            else:  # a repeating texture: whole faces are moved back to the first repeat
                shift = Vector((math.floor(min(c.x for c in corner) + 1e-4), math.floor(min(c.y for c in corner) + 1e-4)))
                corner = [c - shift for c in corner]
                if max(max(c) for c in corner) > 1.01:
                    print(f'CHAR  a face of {o.name} runs over the edge of its texture ({t["key"]})')
            for i, c in zip(poly.loop_indices, corner):
                uv[i].uv = (x + min(c.x, 1) * w, y + min(c.y, 1) * h)

bpy.ops.object.select_all(action='DESELECT')
for o in meshes:
    o.select_set(True)
    name = o.data.uv_layers.active.name
    for layer in [l.name for l in o.data.uv_layers if l.name != name]:
        o.data.uv_layers.remove(o.data.uv_layers[layer])
    o.data.uv_layers[0].name = 'UVMap'
bpy.context.view_layer.objects.active = meshes[0]
if len(meshes) > 1:
    bpy.ops.object.join()
body = bpy.context.view_layer.objects.active
body.data.materials.clear()
material = bpy.data.materials.new(a.name)
material.use_nodes = True
node = material.node_tree.nodes.new('ShaderNodeTexImage')
node.image = base_image
base_image.colorspace_settings.name = 'sRGB'
bsdf = next(n for n in material.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
material.node_tree.links.new(node.outputs['Color'], bsdf.inputs['Base Color'])
if a.cutout:
    material.node_tree.links.new(node.outputs['Alpha'], bsdf.inputs['Alpha'])
    material.surface_render_method = 'DITHERED'
bsdf.inputs['Roughness'].default_value = .8
body.data.materials.append(material)
for poly in body.data.polygons:
    poly.material_index = 0
arm.name, body.name = a.name, a.name + '_Body'
if 'all fingers' in missing:
    missing.remove('all fingers')
    for s in 'lr':
        try:
            print('CHAR  made fingers,', add_fingers(arm, body, s))
        except ValueError as e:
            missing.append(f'fingers ({e})')

if a.tuck_sleeves:
    # Seen from the wearer's eyes, or with the arm stretched out, such an end would show as a cut.
    chest = body.vertex_groups['upper_chest' if 'upper_chest' in names else 'chest']
    to_arm = arm.matrix_world.inverted() @ body.matrix_world
    for s in 'lr':
        top, elbow = (arm.data.bones[f'{b}_{s}'].head_local for b in ('upper_arm', 'lower_arm'))
        group, count = body.vertex_groups[f'upper_arm_{s}'], 0
        for v in body.data.vertices:
            held = next((g.weight for g in v.groups if g.group == group.index), 0)
            t = (to_arm @ v.co - top).dot(elbow - top) / (elbow - top).length_squared
            if held and t < TUCKED:
                share = min(1, 1 - t / TUCKED)
                share *= share
                chest.add([v.index], held * share, 'ADD')
                group.add([v.index], held * (1 - share), 'REPLACE')
                count += 1
        print(f'CHAR  tucked sleeve {s}: {count} points')

# ---- size
points = np.array([body.matrix_world @ v.co for v in body.data.vertices])
low, high = points.min(0), points.max(0)
if a.head:
    k = a.head / ((arm.matrix_world @ arm.data.bones['head'].head_local).z - low[2])
    root = arm
    while root.parent:
        root = root.parent
    root.scale = root.scale * k
    bpy.context.view_layer.update()
    points = np.array([body.matrix_world @ v.co for v in body.data.vertices])
    low, high = points.min(0), points.max(0)
if a.arm or a.forearm:
    # Each arm bone stretches the skin it moves along itself and pushes what follows outwards.
    to_arm = arm.matrix_world.inverted() @ body.matrix_world
    back, metre = to_arm.inverted(), 1 / arm.matrix_world.to_scale().x
    for s in 'lr':
        top, elbow, wrist = (arm.data.bones[f'{b}_{s}'].head_local.copy() for b in ('upper_arm', 'lower_arm', 'hand'))
        upper, lower = elbow - top, wrist - elbow
        now = upper.length + lower.length
        whole = max(now, a.arm * metre) if a.arm else now
        share = a.forearm or lower.length / now
        more_up, more_low = whole * (1 - share) / upper.length - 1, whole * share / lower.length - 1
        stretch = {f'upper_arm_{s}': lambda at: upper * ((at - top).dot(upper) / upper.length_squared * more_up),
                   f'lower_arm_{s}': lambda at: upper * more_up + lower * ((at - elbow).dot(lower) / lower.length_squared * more_low)}
        for b in arm.data.bones[f'hand_{s}'].children_recursive + [arm.data.bones[f'hand_{s}']]:
            stretch[b.name] = lambda at: (upper * more_up + lower * more_low)
        by_index = {g.index: stretch[g.name] for g in body.vertex_groups if g.name in stretch}
        for v in body.data.vertices:
            all_of_it = sum(g.weight for g in v.groups)
            if any(g.group in by_index for g in v.groups):
                at = to_arm @ v.co
                v.co = back @ (at + sum((by_index[g.group](at) * (g.weight / all_of_it) for g in v.groups if g.group in by_index), Vector()))
        bpy.context.view_layer.objects.active = arm
        bpy.ops.object.mode_set(mode='EDIT')
        bones = arm.data.edit_bones
        for b in bones:
            b.use_connect = False
        hand = [bones[f'hand_{s}']] + bones[f'hand_{s}'].children_recursive
        for b in hand:
            b.head, b.tail = b.head + (upper * more_up + lower * more_low), b.tail + (upper * more_up + lower * more_low)
        bones[f'lower_arm_{s}'].head += upper * more_up
        bones[f'lower_arm_{s}'].tail += (upper * more_up + lower * more_low)
        bones[f'upper_arm_{s}'].tail += upper * more_up
        bpy.ops.object.mode_set(mode='OBJECT')
        print(f'CHAR  arm {s}: upper {more_up:+.0%}, forearm {more_low:+.0%}')
    bpy.context.view_layer.objects.active = body
world = arm.matrix_world
head = {b.name: world @ b.head_local for b in arm.data.bones}
fore_long = (head['lower_arm_r'] - head['hand_r']).length
whole = (head['upper_arm_r'] - head['lower_arm_r']).length + fore_long
if whole < .48 or not .44 < fore_long / whole < .53:
    print('CHAR  check the arms: a person has about 0.50 m or more, 45-52 % of it forearm (--arm, --forearm)')
print(f'CHAR {a.name}: {sum(len(q.vertices) - 2 for q in body.data.polygons)} tris, {len(names)} bones, {len(tiles)} texture tile(s), '
      f'height {high[2] - low[2]:.3f}, upper arm {(head["upper_arm_r"] - head["lower_arm_r"]).length:.3f}, '
      f'lower arm {fore_long:.3f} ({fore_long / whole:.0%}), missing: {", ".join(missing) or "nothing"}')

if a.sheet:
    scene = bpy.context.scene
    scene.render.engine = 'BLENDER_EEVEE' if 'BLENDER_EEVEE' in {e.identifier for e in bpy.types.RenderSettings.bl_rna.properties['engine'].enum_items} else 'BLENDER_EEVEE_NEXT'
    scene.render.resolution_x = scene.render.resolution_y = 420
    scene.world = bpy.data.worlds.new('w')
    scene.world.use_nodes = True
    scene.world.node_tree.nodes['Background'].inputs[0].default_value = (.55, .6, .65, 1)
    scene.view_settings.view_transform = 'Standard'
    sun = bpy.data.objects.new('sun', bpy.data.lights.new('sun', 'SUN'))
    sun.data.energy, sun.rotation_euler = 3, (.7, .2, .5)
    camera = bpy.data.objects.new('cam', bpy.data.cameras.new('cam'))
    for o in (sun, camera):
        scene.collection.objects.link(o)
    scene.camera = camera
    camera.data.type = 'ORTHO'
    middle = Vector((low + high) / 2)
    face = head['head'] + Vector((0, 0, .08))
    across = (head['upper_leg_l'] - head['upper_leg_r'])
    front = Vector((across.y, -across.x, 0)).normalized()
    views = [(middle, front, 2.0), (middle, across, 2.0), (middle, -front, 2.0), (face, front, .5)]
    for s in 'lr':
        hand = head[f'hand_{s}'] + (head[f'hand_{s}'] - head[f'lower_arm_{s}']).normalized() * .08
        views += [(hand, front, .3), (hand, Vector((0, 0, 1)), .3)]
    row = []
    open_hand = len(views)
    views += views[4:]
    for i, (at, way, size) in enumerate(views):
        if i == open_hand:  # bend every finger towards the palm
            bpy.context.view_layer.objects.active = arm
            for s in 'lr':
                if f'index_01_{s}' not in names | {b.name for b in arm.data.bones}:
                    continue
                spot = {b.name: b.head_local for b in arm.data.bones}
                out = (spot[f'middle_01_{s}'] - spot[f'hand_{s}']).normalized()
                palm = (spot[f'index_01_{s}'] - spot[f'pinky_01_{s}']).cross(out).normalized() * (-1 if s == 'l' else 1)
                for f in fingers:
                    if f.endswith(s) and not f.startswith('thumb'):
                        bone = arm.pose.bones[f]
                        axis = bone.bone.matrix_local.to_3x3().inverted() @ out.cross(palm)
                        bone.rotation_mode = 'AXIS_ANGLE'
                        bone.rotation_axis_angle = (math.radians(60), *axis)
            bpy.context.view_layer.update()
        way = way.normalized()
        camera.data.ortho_scale = size
        camera.location = at + way * 3
        camera.rotation_euler = way.to_track_quat('Z', 'Y').to_euler()
        scene.render.filepath = os.path.join(a.sheet, f'{a.name}_{i}.png')
        bpy.ops.render.render(write_still=True)
        image = bpy.data.images.load(scene.render.filepath)
        row.append(np.array(image.pixels[:], np.float32).reshape(420, 420, 4))
        os.remove(scene.render.filepath)
    row = np.concatenate(row, 1)
    image = bpy.data.images.new('sheet', row.shape[1], row.shape[0])
    image.pixels = row.ravel().tolist()
    image.filepath_raw, image.file_format = os.path.join(a.sheet, a.name + '.png'), 'PNG'
    image.save()

for bone in arm.pose.bones:
    bone.rotation_mode = 'QUATERNION'
    bone.matrix_basis = Matrix()
bpy.ops.object.select_all(action='DESELECT')
arm.select_set(True), body.select_set(True)
bpy.context.view_layer.objects.active = arm
bpy.ops.export_scene.fbx(
    filepath=os.path.join(a.out, a.name + '.fbx'), use_selection=True, object_types={'ARMATURE', 'MESH'},
    add_leaf_bones=False, bake_anim=False, apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
    axis_forward='-Z', axis_up='Y', path_mode='STRIP', embed_textures=False, mesh_smooth_type='FACE',
    use_armature_deform_only=False, primary_bone_axis='Y', secondary_bone_axis='X')
