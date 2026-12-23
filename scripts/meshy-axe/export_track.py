# Bakes the weapon's path of the two-handed axe take to JSON (read by BodySwingTrack.cs).
# blender -b --python export_track.py -- roman/lod0.glb Meshy_2H_Axe_Attack.haft.json
# The haft, grips and elbows of the take, in the fighter's own frame (x right, y up, z forward), smoothed.
import bpy,sys,math,json
from mathutils import Vector
src,out=sys.argv[sys.argv.index('--')+1:]
bpy.ops.wm.read_factory_settings(use_empty=True); sc=bpy.context.scene; sc.render.fps=60
bpy.ops.import_scene.gltf(filepath=src)
rig=next(o for o in bpy.data.objects if o.type=='ARMATURE'); act=bpy.data.actions['axeAttack2H']
for t in list(rig.animation_data.nla_tracks): rig.animation_data.nla_tracks.remove(t)
rig.animation_data.action=act
if act.slots: rig.animation_data.action_slot=act.slots[0]
so=bpy.data.objects['socket_axe_2h_r']; W=rig.matrix_world
B=lambda n:W@rig.pose.bones[n].head
U=lambda v:Vector((-v.x,v.z,-v.y))
flat=lambda v,n:(v-n*v.dot(n)).normalized()
rows=[]; n=170; pelvis=[]
restq=(W@rig.data.bones['hips'].matrix_local).to_quaternion()
for f in range(n+1):
    sc.frame_set(f); m=so.matrix_world
    haft=-m.col[1].to_3d().normalized(); edge=m.col[0].to_3d().normalized()
    mid=(B('upper_arm_l')+B('upper_arm_r'))/2
    arm=((B('upper_arm_r')-B('lower_arm_r')).length+(B('lower_arm_r')-B('hand_r')).length)
    r={'grip':(m.translation-mid)/arm,'haft':haft,'edge':edge}
    for s,S in (('r','R'),('l','L')):
        sh,el,wr=B('upper_arm_'+s),B('lower_arm_'+s),B('hand_'+s)
        k=(B('Index.01.'+S)+B('Little.01.'+S))/2-wr
        r['knuckles_'+s]=flat(k,haft)
        r['elbow_'+s]=flat(el-sh,(wr-sh).normalized())
    q=(W@rig.pose.bones['hips'].matrix).to_quaternion()@restq.inverted(); q=Vector((q.x,-q.z,q.y,q.w)); q=q if not pelvis or q.dot(pelvis[-1])>=0 else -q; pelvis.append(q)
    rows.append({k:U(v) for k,v in r.items()})
def smooth(key,sig):
    o=[]
    for f in range(n+1):
        s=Vector(); w=0
        for d in range(-8,9):
            g=min(n,max(0,f+d)); a=math.exp(-d*d/(2*sig*sig)); s+=rows[g][key]*a; w+=a
        # The grip runs round the shoulders: averaged as points it would cut the corner and pull
        # the arms in at the fastest moment. Its direction and its distance are smoothed apart.
        if key=='grip':
            r=sum(rows[min(n,max(0,f+d))]['grip'].length*math.exp(-d*d/(2*sig*sig)) for d in range(-8,9))/w
            s=sum((rows[min(n,max(0,f+d))]['grip'].normalized()*math.exp(-d*d/(2*sig*sig)) for d in range(-8,9)),Vector()).normalized()*r
            o.append(s)
        else: o.append(s.normalized())
    return o
data={'length':n/60}
for k in rows[0]:
    sig=2.5 if k.startswith('elbow') or k.startswith('knuckles') else 1.2
    data[k.replace('_r','Right').replace('_l','Left')]=[{a:round(c,4) for a,c in zip('xyz',v)} for v in smooth(k,sig)]
data['pelvis']=[]
for f in range(n+1):
    q=sum((pelvis[min(n,max(0,f+d))]*math.exp(-d*d/8) for d in range(-6,7)),Vector((0,0,0,0))); q=q/math.sqrt(sum(c*c for c in q)); data['pelvis'].append({a:round(c,4) for a,c in zip('xyzw',q)})
json.dump(data,open(out,'w'),separators=(',',':'))
