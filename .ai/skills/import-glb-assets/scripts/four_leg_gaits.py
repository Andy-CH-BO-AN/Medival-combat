"""Puts the gaits of one four-legged animal on another whose skeleton is quite different (used by mount_to_fbx.py --gaits).

The donor is a Rigify-style rig with DEF-* bones (thigh, shin, foot, toe_3; scapula, upper_arm, forearm,
hand, digit_3; pelvis, spine.01-06, neck.01-03, head, tail.01-09), nose along -Y.
The receiver may have any names and any hierarchy: its limbs, back, neck and tail are found by where the
bones are when it stands.

- Back: every body bone is carried by the donor's back at the same place between hips and shoulders, so a
  hip that hangs on the wrong parent still moves with the hips.
- Legs: each segment turns as much as the donor's, then hip, knee and hock are corrected so that the paw goes
  exactly where the donor's does, scaled by leg length. That keeps the paws on the ground and the stride true.
- Neck and tail turn as the donor's do, spread over however many bones there are. All else keeps to its parent.
"""
import math

import bpy
import numpy as np
from mathutils import Matrix, Quaternion, Vector

SPINE = ['DEF-pelvis'] + [f'DEF-spine.0{i}' for i in range(1, 7)]
NECK = ['DEF-neck.01', 'DEF-neck.02', 'DEF-neck.03', 'DEF-head']
TAIL = [f'DEF-tail.0{i}' for i in range(1, 10)]
LEG = {'rear': ['DEF-thigh', 'DEF-shin', 'DEF-foot', 'DEF-toe_3.01', 'DEF-toe_3.02'],
       'front': ['DEF-upper_arm', 'DEF-forearm', 'DEF-hand', 'DEF-digit_3.01', 'DEF-digit_3.02']}


def rigid(m):
    at, turn, _ = m.decompose()
    return Matrix.Translation(at) @ turn.to_matrix().to_4x4()


def about(point, turn, move=Vector()):
    return Matrix.Translation(point + move) @ turn.to_matrix().to_4x4() @ Matrix.Translation(-point)


class Gaits:
    def __init__(self, path, clips, play, supple=1.0):
        """clips: {name here: name in the donor file}. play(object, action) sets an action on an object.
        supple: how much of the donor's bending back to keep; a rider is thrown about by all of it."""
        self.supple = supple
        before = set(bpy.data.objects), set(bpy.data.actions)
        bpy.ops.import_scene.gltf(filepath=path)
        fresh = [o for o in bpy.data.objects if o not in before[0]]
        arm = next(o for o in fresh if o.type == 'ARMATURE')
        actions = {x.name: x for x in bpy.data.actions if x not in before[1]}
        names = SPINE + NECK + TAIL + [f'{b}.{s}' for l in LEG.values() for b in l for s in 'LR']
        scene = bpy.context.scene
        self.rest = {n: rigid(arm.matrix_world @ arm.data.bones[n].matrix_local) for n in names}
        self.moved, self.length = {}, {}
        for name, theirs in clips.items():
            action = actions[theirs]
            play(arm, action)
            first, last = action.frame_range
            count = int(round(last - first))
            self.length[name] = count
            frames = []
            for f in range(count + 1):
                t = first + (last - first) * f / count
                scene.frame_set(int(t), subframe=t - int(t))
                frames.append({n: rigid(arm.matrix_world @ arm.pose.bones[n].matrix) @ self.rest[n].inverted() for n in names})
            self.moved[name] = frames
        for o in fresh:
            bpy.data.objects.remove(o, do_unlink=True)
        for x in actions.values():
            bpy.data.actions.remove(x)
        self.mid = {n: (self.rest[n].translation + self.rest[m].translation) / 2 for n, m in zip(SPINE, SPINE[1:] + ['DEF-neck.01'])}
        self.mid['DEF-pelvis'] = Vector((0, self.rest['DEF-thigh.L'].translation.y, self.rest['DEF-pelvis'].translation.z))

    # ---- the receiver

    def fit(self, rest, parents):
        """rest: {bone: matrix as it stands}, parents: {bone: parent or None}, parents before children."""
        self.on, self.parents = rest, parents
        at = {n: m.translation for n, m in rest.items()}
        kids = {n: [c for c, p in parents.items() if p == n] for n in rest}
        tall = max(p.z for p in at.values())
        ends = [n for n in rest if not kids[n]]
        legs = []
        for n in ends:
            if at[n].z > 0.09 * tall or abs(at[n].x) < 0.05 * tall:
                continue
            chain = [n]
            while parents[chain[0]] and abs(at[parents[chain[0]]].x) > 0.065 * tall:
                chain.insert(0, parents[chain[0]])
            legs.append(chain)
        assert len(legs) == 4, legs
        legs.sort(key=lambda c: at[c[0]].y)
        self.legs = {}
        for end, pair in (('front', legs[:2]), ('rear', legs[2:])):
            # The same joint left and right, even where the model was made with one foot lifted.
            low = [[i for i, b in enumerate(c) if at[b].z < 0.12 * at[c[0]].z] or [len(c) - 1] for c in pair]
            paw = min(i[0] for i in low)
            assert paw >= 2, (pair, paw)  # a short leg may have no wrist of its own
            for chain in pair:
                self.legs[end, 'L' if at[chain[0]].x > 0 else 'R'] = (chain, paw)
        in_leg = {b for c, _ in self.legs.values() for b in c}
        self.hips = np.mean([at[self.legs['rear', s][0][0]].y for s in 'LR'])
        self.shoulders = np.mean([at[self.legs['front', s][0][0]].y for s in 'LR'])

        def path(end):
            out = [end]
            while parents[out[0]]:
                out.insert(0, parents[out[0]])
            return out
        middle = [n for n in ends if n not in in_leg]
        tail = path(max(middle, key=lambda n: at[n].y))
        self.tail = [n for n in tail if at[n].y > self.hips and tail.index(n) >= tail.index(next(b for b in tail if at[b].y > self.hips + 0.02 * tall))]
        neck = path(max(middle, key=lambda n: at[n].z - at[n].y))
        self.neck = [n for n in neck if at[n].y < self.shoulders - 0.02 * tall and at[n].z > 0.5 * tall][:6]
        self.k = {end: np.mean([(at[self.legs[end, s][0][0]] - at[self.legs[end, s][0][self.legs[end, s][1]]]).z for s in 'LR'])
                  / (self.rest[LEG[end][0] + '.L'].translation - self.rest[LEG[end][3] + '.L'].translation).z for end in LEG}
        self.scale = (self.k['front'] + self.k['rear']) / 2
        # Where each paw stands under its hip, the same left and right, though the model may have been made in a step.
        self.stand = {}
        for end in LEG:
            off = {s: at[self.legs[end, s][0][self.legs[end, s][1]]] - at[self.legs[end, s][0][0]] for s in 'LR'}
            y, z = np.mean([o.y for o in off.values()]), np.mean([at[self.legs[end, s][0][self.legs[end, s][1]]].z for s in 'LR'])
            hip = np.mean([at[self.legs[end, s][0][0]].y for s in 'LR'])
            for s in 'LR':
                p = at[self.legs[end, s][0][self.legs[end, s][1]]]
                self.stand[end, s] = Vector((p.x, hip + y, z))
        print('GAITS legs', {f'{e} {s}': f'{c[0]}..{c[p]}' for (e, s), (c, p) in self.legs.items()})
        print('GAITS neck', self.neck, 'tail', self.tail, 'scale', round(self.scale, 2))

    def back(self, frame, p):
        """How the back carries a point: the donor's back at the same place between hips and shoulders."""
        hip, shoulder = self.rest['DEF-thigh.L'].translation.y, self.rest['DEF-upper_arm.L'].translation.y
        y = hip + (p.y - self.hips) / (self.shoulders - self.hips) * (shoulder - hip)
        ys = [self.mid[n].y for n in SPINE]  # falling: the nose is along -Y
        i = next((i for i in range(len(ys) - 1) if y >= ys[i + 1]), len(ys) - 2)
        t = min(1, max(0, (ys[i] - y) / (ys[i] - ys[i + 1])))
        a, b = frame[SPINE[i]], frame[SPINE[i + 1]]
        q = self.mid[SPINE[i]].lerp(self.mid[SPINE[i + 1]], t)
        move = (a @ q).lerp(b @ q, t) - q
        turn = Quaternion().slerp(a.to_quaternion().slerp(b.to_quaternion(), t), self.supple)
        move *= self.supple
        centre = Vector((0, p.y, q.z * self.scale))
        return about(centre, turn, move * self.scale)

    @staticmethod
    def along(frame, bones, t):
        """The turn of a chain of donor bones at a share t of its length."""
        x = t * (len(bones) - 1)
        i = min(int(x), len(bones) - 2)
        return frame[bones[i]].to_quaternion().slerp(frame[bones[i + 1]].to_quaternion(), x - i)

    def pose(self, clip, f):
        """{bone: how far it has moved from where it stands}, as matrices in the receiver's space."""
        frame = self.moved[clip][f]
        out = {}
        legs = {b: (key, i) for key, (c, _) in self.legs.items() for i, b in enumerate(c)}
        for n, up in self.parents.items():
            at = self.on[n].translation
            if n in legs:
                if legs[n][1] == 0:
                    self.leg(frame, *legs[n][0], out)
            elif n in self.neck:
                turn = self.along(frame, NECK, min(1, (self.neck.index(n) + 1) / min(4, len(self.neck))))
                out[n] = about(at, turn, (out[up] if up else self.back(frame, at)) @ at - at)
            elif n in self.tail:
                turn = self.along(frame, TAIL, self.tail.index(n) / max(1, len(self.tail) - 1))
                out[n] = about(at, turn, out[up] @ at - at)
            elif up and self.after(up):
                out[n] = out[up]
            else:
                out[n] = self.back(frame, at)
        return out

    def after(self, n):
        return n in self.neck or n in self.tail or (self.parents[n] is not None and self.after(self.parents[n]))

    def leg(self, frame, end, side, out):
        chain, paw = self.legs[end, side]
        at = [self.on[b].translation for b in chain]
        k = self.k[end]
        hip = self.back(frame, at[0]) @ at[0]
        if end == 'front':  # the shoulder blade slides on the ribs
            d = self.rest['DEF-upper_arm.' + side].translation
            own = frame['DEF-upper_arm.' + side] @ d - d
            ribs = frame['DEF-spine.06'] @ d - d
            hip = hip + (own - ribs) * k * 0.7
        turns = [frame[f'{LEG[end][min(i, 2)]}.{side}'].to_quaternion() for i in range(paw)]
        toe = frame[f'{LEG[end][3]}.{side}'].to_quaternion()
        tip = frame[f'{LEG[end][4]}.{side}'].to_quaternion()
        d = self.rest[f'{LEG[end][3]}.{side}'].translation
        goal = self.stand[end, side] + (frame[f'{LEG[end][3]}.{side}'] @ d - d) * k
        whole = sum((b - a).length for a, b in zip(at, at[1:paw + 1]))
        reach = goal - hip
        if reach.length > whole * 0.985:
            goal = hip + reach * (whole * 0.985 / reach.length)

        def joints(bend):
            p, points = hip, [hip]
            spread = Quaternion((0, 1, 0), bend[3])
            for i in range(paw):
                q = spread @ Quaternion((1, 0, 0), bend[min(i, 2)]) @ turns[i]
                p = p + q @ (at[i + 1] - at[i])
                points.append(p)
            return points
        # Bends of hip, knee and hock about the sideways axis and of the hip outwards: least squares, small steps.
        bend = np.zeros(4)
        ease = np.diag([1, 1, 1.6, 1.0]) * 0.02 * whole ** 2
        for _ in range(14):
            miss = np.array(goal - joints(bend)[-1])
            if np.linalg.norm(miss) < 1e-4:
                break
            jac = np.array([(np.array(joints(bend + np.eye(4)[i] * 1e-3)[-1]) - np.array(joints(bend)[-1])) / 1e-3 for i in range(4)]).T
            bend += np.linalg.solve(jac.T @ jac + ease * 0.05, jac.T @ miss)
        points = joints(bend)
        spread = Quaternion((0, 1, 0), bend[3])
        for i in range(paw):
            q = spread @ Quaternion((1, 0, 0), bend[min(i, 2)]) @ turns[i]
            out[chain[i]] = about(at[i], q, points[i] - at[i])
        out[chain[paw]] = about(at[paw], toe, points[paw] - at[paw])
        for i in range(paw + 1, len(chain)):
            out[chain[i]] = about(at[i], tip, out[chain[i - 1]] @ at[i] - at[i])
        self.misses.append((goal - points[paw]).length)

    misses = []

    def speed(self, clip):
        """The ground speed the paws are made for (m/s): how fast a paw goes back while it is down."""
        got = []
        frames = self.moved[clip]
        for end in LEG:
            for side in 'LR':
                n = f'{LEG[end][3]}.{side}'
                p = self.rest[n].translation
                path = [f[n] @ p for f in frames]
                floor = min(q.z for q in path)
                got += [(b.y - a.y) * 30 * self.k[end] for a, b in zip(path, path[1:]) if max(a.z, b.z) < floor + 0.03 and b.y > a.y]
        return float(np.median(got)) if got else 0
