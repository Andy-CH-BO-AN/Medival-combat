# blender -b --factory-startup --python scripts/meshy-punch/export_clip.py -- byzantine_notex.glb medival_combat/Assets/_Project/Animations/Meshy/Meshy_Punch.fbx
# Skeleton-only FBX of SagaBurst's Meshy unarmed punch (from Punch_Combo_1 on byzantine-cataphract-t5),
# rest pose turned to a clean T-pose for Unity's Humanoid avatar.
# Clip plays a left punch natively (guard -> windup -> full extension -> smooth recovery to guard);
# Unity mirrors it for the right punch.
import bpy, sys
from mathutils import Matrix, Vector

src, out = sys.argv[sys.argv.index('--') + 1:]
FPS = 60
# Frames in punchCombo at 60 fps:
#   f=10 (0.167s): clean boxing guard
#   f=24 (0.400s): windup coiled just before fast travel
#   f=38 (0.633s): full left jab extension (peak Lfwd=+0.705, right fist tucked at chin)
#   f=40 (0.667s): end of impact hold
# Followed by 18 frames (0.30s) smooth recovery back to the f=10 guard pose.
START_F = 10
END_F = 40
RECOVER_F = 18

BONE_MAP = [
    ('mixamorig:Hips', 'hips'),
    ('mixamorig:Spine', 'spine'),
    ('mixamorig:Spine1', 'chest'),
    ('mixamorig:Spine2', 'upper_chest'),
    ('mixamorig:Neck', 'neck'),
    ('mixamorig:Head', 'head'),
    ('mixamorig:LeftShoulder', 'clavicle_l'),
    ('mixamorig:LeftArm', 'upper_arm_l'),
    ('mixamorig:LeftForeArm', 'lower_arm_l'),
    ('mixamorig:LeftHand', 'hand_l'),
    ('mixamorig:RightShoulder', 'clavicle_r'),
    ('mixamorig:RightArm', 'upper_arm_r'),
    ('mixamorig:RightForeArm', 'lower_arm_r'),
    ('mixamorig:RightHand', 'hand_r'),
    ('mixamorig:LeftUpLeg', 'upper_leg_l'),
    ('mixamorig:LeftLeg', 'lower_leg_l'),
    ('mixamorig:LeftFoot', 'foot_l'),
    ('mixamorig:LeftToeBase', 'toe_l'),
    ('mixamorig:RightUpLeg', 'upper_leg_r'),
    ('mixamorig:RightLeg', 'lower_leg_r'),
    ('mixamorig:RightFoot', 'foot_r'),
    ('mixamorig:RightToeBase', 'toe_r'),
]

bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
sc.render.fps = FPS
bpy.ops.import_scene.gltf(filepath=src)
rig = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
act = bpy.data.actions['punchCombo']
for t in list(rig.animation_data.nla_tracks):
    rig.animation_data.nla_tracks.remove(t)
rig.animation_data.action = act
if act.slots:
    rig.animation_data.action_slot = act.slots[0]

src_to_dst = dict(BONE_MAP)
names = [dst for _, dst in BONE_MAP]
W = rig.matrix_world

def rot(m):
    return m.to_quaternion().to_matrix()

rest = {dst: (rot(W @ rig.data.bones[src_b].matrix_local), W @ rig.data.bones[src_b].head_local) for src_b, dst in BONE_MAP}
parent = {}
for src_b, dst in BONE_MAP:
    p = rig.data.bones[src_b].parent
    parent[dst] = src_to_dst[p.name] if p and p.name in src_to_dst else None

# Turn arm rest pose into a clean horizontal T-pose for Unity's Humanoid avatar.
new = {b: [rest[b][0].copy(), rest[b][1].copy()] for b in names}
for s, x in (('l', 1), ('r', -1)):
    chain = [f'upper_arm_{s}', f'lower_arm_{s}', f'hand_{s}']
    p = rest[chain[0]][1].copy()
    for i, b in enumerate(chain):
        if i < 2:
            v = rest[chain[i + 1]][1] - rest[b][1]
            q = v.rotation_difference(Vector((x, 0, 0))).to_matrix()
        else:
            src_b = 'mixamorig:LeftHand' if s == 'l' else 'mixamorig:RightHand'
            v = (W @ rig.data.bones[src_b].tail_local) - rest[b][1]
            q = v.rotation_difference(Vector((x, 0, 0))).to_matrix()
            v = Vector((0, 0, 0))
        new[b] = [q @ rest[b][0], p.copy()]
        p = p + Vector((x, 0, 0)) * v.length

# Sample world poses of the take from START_F..END_F
poses = []
for f in range(START_F, END_F + 1):
    sc.frame_set(f)
    poses.append({dst: (rot(W @ rig.pose.bones[src_b].matrix), W @ rig.pose.bones[src_b].head) for src_b, dst in BONE_MAP})

# Rebuild clean skeleton-only armature
bpy.ops.object.select_all(action='SELECT')
bpy.ops.object.delete()
for a in list(bpy.data.actions):
    bpy.data.actions.remove(a)

arm = bpy.data.armatures.new('MeshyRig')
o = bpy.data.objects.new('MeshyRig', arm)
sc.collection.objects.link(o)
bpy.context.view_layer.objects.active = o
bpy.ops.object.mode_set(mode='EDIT')
for b in names:
    e = arm.edit_bones.new(b)
    e.head = (0, 0, 0)
    e.tail = (0, 0.1, 0)
    e.matrix = Matrix.Translation(new[b][1]) @ new[b][0].to_4x4()
    e.length = 0.1
for b in names:
    if parent[b]:
        arm.edit_bones[b].parent = arm.edit_bones[parent[b]]

bpy.ops.object.mode_set(mode='POSE')
a = bpy.data.actions.new('Melee_Unarmed_Punch')
o.animation_data_create()
o.animation_data.action = a

# Record local quaternions and hips location for START_F..END_F
local_rots = {b: [] for b in names}
hips_locs = []
last = {}
for idx, pose in enumerate(poses):
    for b in names:
        pb = o.pose.bones[b]
        pb.rotation_mode = 'QUATERNION'
        pb.matrix = Matrix.Translation(pose[b][1]) @ pose[b][0].to_4x4()
        bpy.context.view_layer.update()
        if idx and pb.rotation_quaternion.dot(last[b]) < 0:
            pb.rotation_quaternion.negate()
        q = pb.rotation_quaternion.copy()
        last[b] = q
        local_rots[b].append(q)
        if b == 'hips':
            hips_locs.append(pb.location.copy())

# Append smooth recovery back to the starting boxing guard (idx 0)
for step in range(1, RECOVER_F + 1):
    u = step / RECOVER_F
    t = u * u * (3.0 - 2.0 * u)
    for b in names:
        q0 = local_rots[b][END_F - START_F]
        q1 = local_rots[b][0]
        if q0.dot(q1) < 0:
            q1 = -q1
        q = q0.slerp(q1, t)
        if q.dot(last[b]) < 0:
            q = -q
        last[b] = q
        local_rots[b].append(q)
    hips_locs.append(hips_locs[END_F - START_F].lerp(hips_locs[0], t))

total_frames = len(hips_locs) - 1
for f in range(total_frames + 1):
    for b in names:
        pb = o.pose.bones[b]
        pb.rotation_mode = 'QUATERNION'
        pb.rotation_quaternion = local_rots[b][f]
        pb.keyframe_insert('rotation_quaternion', frame=f)
        if b == 'hips':
            pb.location = hips_locs[f]
            pb.keyframe_insert('location', frame=f)

sc.name = 'Melee_Unarmed_Punch'
bpy.ops.object.mode_set(mode='OBJECT')
sc.frame_start = 0
sc.frame_end = total_frames
sc.frame_set(0)
print(f'Exported Melee_Unarmed_Punch: {total_frames} frames ({total_frames / FPS:.3f}s), windup={(24 - START_F) / FPS:.3f}s, strike={(38 - START_F) / FPS:.3f}s')
bpy.ops.export_scene.fbx(
    filepath=out,
    object_types={'ARMATURE'},
    add_leaf_bones=False,
    bake_anim=True,
    bake_anim_use_all_bones=True,
    bake_anim_use_nla_strips=False,
    bake_anim_use_all_actions=False,
    bake_anim_simplify_factor=0.0,
    axis_forward='-Z',
    axis_up='Y',
    apply_scale_options='FBX_SCALE_ALL',
)
