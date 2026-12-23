# blender -b --python export_clip.py -- roman/lod0.glb Meshy_2H_Axe_Attack.fbx
# Skeleton-only FBX of SagaBurst's Meshy two-handed axe attack, rest pose turned from A to T.
import bpy,sys
from mathutils import Matrix,Vector
src,out=sys.argv[sys.argv.index('--')+1:]
FPS=60
bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene; sc.render.fps=FPS
bpy.ops.import_scene.gltf(filepath=src)
rig=next(o for o in bpy.data.objects if o.type=='ARMATURE')
act=bpy.data.actions['axeAttack2H']
for t in list(rig.animation_data.nla_tracks): rig.animation_data.nla_tracks.remove(t)
rig.animation_data.action=act
if act.slots: rig.animation_data.action_slot=act.slots[0]
n=int(round(act.frame_range[1])); print('frames',n,'seconds',n/FPS)
names=['hips','spine','chest','neck','head']+[f'{b}_{s}' for s in 'lr' for b in ('clavicle','upper_arm','lower_arm','hand','upper_leg','lower_leg','foot','toe')]
W=rig.matrix_world
def rot(m): return m.to_quaternion().to_matrix()
rest={b:(rot(W@rig.data.bones[b].matrix_local),W@rig.data.bones[b].head_local) for b in names}
head=lambda b:W@rig.data.bones[b].head_local
# --- rest pose to T
new={b:[rest[b][0].copy(),rest[b][1].copy()] for b in names}
for s,x in (('l',1),('r',-1)):
    chain=[f'upper_arm_{s}',f'lower_arm_{s}',f'hand_{s}']
    p=rest[chain[0]][1].copy()
    for i,b in enumerate(chain):
        if i<2:
            v=rest[chain[i+1]][1]-rest[b][1]
            q=v.rotation_difference(Vector((x,0,0))).to_matrix()
        else:
            S=s.upper(); f=(head(f'Middle.01.{S}')-rest[b][1]).normalized()
            k=head(f'Index.01.{S}')-head(f'Little.01.{S}'); k=(k-f*k.dot(f)).normalized()
            a=Matrix((f,k,f.cross(k))).transposed()
            tf=Vector((x,0,0)); tk=Vector((0,-1,0)); t=Matrix((tf,tk,tf.cross(tk))).transposed()
            q=t@a.transposed(); v=Vector((0,0,0))
        new[b]=[q@rest[b][0],p.copy()]
        p=p+Vector((x,0,0))*v.length
# --- world poses of the take
poses=[]
for f in range(n+1):
    sc.frame_set(f)
    poses.append({b:(rot(W@rig.pose.bones[b].matrix),W@rig.pose.bones[b].head) for b in names})
parent={b:(rig.data.bones[b].parent.name if rig.data.bones[b].parent and rig.data.bones[b].parent.name in names else None) for b in names}
print(parent)
bpy.ops.object.select_all(action='SELECT'); bpy.ops.object.delete()
for a in list(bpy.data.actions): bpy.data.actions.remove(a)
arm=bpy.data.armatures.new('MeshyRig'); o=bpy.data.objects.new('MeshyRig',arm); sc.collection.objects.link(o)
bpy.context.view_layer.objects.active=o; bpy.ops.object.mode_set(mode='EDIT')
for b in names:
    e=arm.edit_bones.new(b); e.head=(0,0,0); e.tail=(0,0.1,0)
    e.matrix=Matrix.Translation(new[b][1])@new[b][0].to_4x4(); e.length=0.1
for b in names:
    if parent[b]: arm.edit_bones[b].parent=arm.edit_bones[parent[b]]
bpy.ops.object.mode_set(mode='POSE')
a=bpy.data.actions.new('Melee_2H_Axe_Attack'); o.animation_data_create(); o.animation_data.action=a
order=[b for b in names]
for f in range(n+1):
    for b in order:
        pb=o.pose.bones[b]; pb.rotation_mode='QUATERNION'
        pb.matrix=Matrix.Translation(poses[f][b][1])@poses[f][b][0].to_4x4()
        bpy.context.view_layer.update()
        if f and pb.rotation_quaternion.dot(last[b])<0: pb.rotation_quaternion.negate()
        if not f and b==order[0]: last={}
        last[b]=pb.rotation_quaternion.copy()
        pb.keyframe_insert('rotation_quaternion',frame=f)
        if b=='hips' : pb.keyframe_insert('location',frame=f)
        elif f==0: pb.location=pb.location
err=0
for f in range(0,n+1,10):
    sc.frame_set(f)
    for b in names: err=max(err,(o.pose.bones[b].head-poses[f][b][1]).length)
print('max joint error (m)',err)
sc.name='Melee_2H_Axe_Attack'; bpy.ops.object.mode_set(mode='OBJECT'); sc.frame_start=0; sc.frame_end=n; sc.frame_set(0)
bpy.ops.export_scene.fbx(filepath=out,object_types={'ARMATURE'},add_leaf_bones=False,bake_anim=True,bake_anim_use_all_bones=True,
    bake_anim_use_nla_strips=False,bake_anim_use_all_actions=False,bake_anim_simplify_factor=0.0,axis_forward='-Z',axis_up='Y',apply_scale_options='FBX_SCALE_ALL')
