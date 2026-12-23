"""Gives a rig without finger bones its fingers: finds them in the hand's mesh, adds the bones, weights the skin.

Used by character_to_fbx.py. For each hand:
1. Measure how far every hand vertex is from the wrist, along the surface.
2. Go from the farthest vertex inwards. Separate patches are fingers; where two patches meet is the
   web between them. The patch that starts nearest the wrist is the thumb.
3. Game hands are too coarse (often 50 to 150 points) to weight finger by finger without tearing, so
   the other four are one sheet: all bend at the same distances from the wrist, and only which
   finger's bone moves a point depends on where it lies across the hand.
4. Three bones per finger, thumb_01_l ... pinky_03_r, and weights that blend across each joint.
"""
import heapq

import bpy
import numpy as np

FINGERS = ('index', 'middle', 'ring', 'pinky')
THUMB_ROOT = .4     # where the thumb starts, as a share of the way from the wrist to where it leaves the palm
BALL_OF_THUMB = .2  # how far around the thumb's first bone the palm moves with it, as a share of the hand


def add_fingers(arm, body, side):
    """Returns a line saying what was found, or raises ValueError."""
    me = body.data
    to_arm = arm.matrix_world.inverted() @ body.matrix_world
    points = np.array([to_arm @ v.co for v in me.vertices])
    group = body.vertex_groups[f'hand_{side}'].index
    weight = np.array([next((g.weight for g in v.groups if g.group == group), 0) for v in me.vertices])
    hand = np.nonzero(weight > .5)[0]
    wrist = np.array(arm.data.bones[f'hand_{side}'].head_local)
    elbow = np.array(arm.data.bones[f'lower_arm_{side}'].head_local)

    # Vertices split along texture seams are one point of the surface.
    weld, node_of, scale = {}, {}, np.linalg.norm(wrist - elbow)
    for v in hand:
        node_of[v] = weld.setdefault(tuple(np.round(points[v] / scale, 4)), len(weld))
    at = np.zeros((len(weld), 3))
    for v, n in node_of.items():
        at[n] = points[v]
    near = [set() for _ in at]
    edge = set()
    for e in me.edges:
        a, b = e.vertices
        if a in node_of and b in node_of:
            near[node_of[a]].add(node_of[b]), near[node_of[b]].add(node_of[a])
        elif a in node_of or b in node_of:
            edge.add(node_of[a] if a in node_of else node_of[b])
    outward = (wrist - elbow) / scale
    along = (at - wrist) @ outward
    start = along.min() + .2 * np.ptp(along)  # skin weighted to the arm can reach as far as the thumb's root
    edge = {n for n in edge if along[n] < start}
    if not edge:
        edge = set(np.argsort(along)[:max(4, len(at) // 20)])

    far = np.full(len(at), np.inf)
    todo, loose = [(0.0, n) for n in edge], 0
    for _, n in todo:
        far[n] = 0
    while todo:
        d, n = heapq.heappop(todo)
        if d > far[n]:
            continue
        for m in near[n]:
            k = d + np.linalg.norm(at[n] - at[m])
            if k < far[m]:
                far[m] = k
                heapq.heappush(todo, (k, m))
        if not todo and np.isinf(far).any():  # a piece that hangs loose: reach it across the gap
            here, there = np.nonzero(np.isfinite(far))[0], np.nonzero(np.isinf(far))[0]
            gap = np.linalg.norm(at[here][:, None] - at[there][None], axis=2)
            i, k = np.unravel_index(gap.argmin(), gap.shape)
            near[here[i]].add(there[k]), near[there[k]].add(here[i])
            loose += 1
            heapq.heappush(todo, (far[here[i]], here[i]))
    ok = np.isfinite(far)
    size = far[ok].max()

    # Patches, from the tips inwards; a patch worth a finger is kept as it was when it met another.
    patch, members, top, kept = {}, {}, {}, []

    def root(n):
        while patch[n] != n:
            n = patch[n]
        return n

    done = set()
    for n in sorted(np.nonzero(ok)[0], key=lambda n: -far[n]):
        patch[n], members[n], top[n] = n, [n], far[n]
        for r in {root(m) for m in near[n] if m in patch and m != n}:
            mine = root(n)
            if r == mine:
                continue
            if min(top[r], top[mine]) - far[n] > .08 * size:
                for one in (r, mine):
                    if one not in done:
                        kept.append((far[n], list(members[one])))
                        done.add(one)
            old, new = (r, mine) if top[r] >= top[mine] else (mine, r)
            patch[new] = old
            members[old] += members[new]
            if new in done:  # what holds a finger already is palm from here on
                done.add(old)
    if len(kept) < 2:
        raise ValueError(f'hand_{side}: found {len(kept)} finger(s) in {len(at)} points')

    def base_of(f):
        level, who = f
        ring = [n for n in who if far[n] < level + .12 * size] or who
        return at[ring].mean(0)

    thumb = min(kept, key=lambda f: (base_of(f) - wrist) @ outward)
    webs = [level for level, who in kept if who is not thumb[1] and level > thumb[0] + .05 * size]
    knuckle = np.clip(np.median(webs) - .18 * size if webs else .48 * size, .42 * size, .52 * size)
    is_thumb = np.zeros(len(at), bool)
    is_thumb[thumb[1]] = True
    block = np.nonzero(ok & ~is_thumb & (far > knuckle - .08 * size))[0]
    if len(block) < 8 or is_thumb.sum() < 3:
        raise ValueError(f'hand_{side}: {len(block)} points in the fingers, {is_thumb.sum()} in the thumb')

    # The four fingers bend as one sheet: a line down its middle, cut lengthwise into fingers.
    # Across the hand: the widest way it spreads once its length and its curl are taken out.
    away = far[block] / size
    x = np.stack([np.ones(len(block)), away, away ** 2], 1)
    spread = at[block] - x @ np.linalg.lstsq(x, at[block], rcond=None)[0]
    across = np.linalg.svd(spread)[2][0]
    across *= np.sign(across @ (at[block].mean(0) - at[thumb[1]].mean(0)))

    def middle(level):
        """The sheet's middle at this distance from the wrist: a line fitted to the points around it."""
        w = np.exp(-((far[block] - level) / (.12 * size)) ** 2)
        flattened = at[block] - np.outer(at[block] @ across, across)
        x = np.stack([np.ones(len(block)), far[block] - level], 1) * w[:, None] ** .5
        return np.linalg.lstsq(x, flattened * w[:, None] ** .5, rcond=None)[0][0]

    place = at[block] @ across
    tips = far[block] > .72 * size
    centre = np.quantile(place[tips], [.125, .375, .625, .875])
    for _ in range(20):
        nearest = abs(place[tips][:, None] - centre).argmin(1)
        centre = np.array([place[tips][nearest == i].mean() if (nearest == i).any() else centre[i] for i in range(4)])
    finger = abs(place[:, None] - centre).argmin(1)

    made, skin = [], {}

    def weigh(n, name, levels, blend):
        bend = [np.clip((far[n] - level) / blend * .5 + .5, 0, 1) for level in levels]
        skin[n] = [(f'hand_{side}', 1 - bend[0])] + [
            (f'{name}_0{i + 1}_{side}', bend[i] * (1 - (bend[i + 1] if i < 2 else 0))) for i in range(3)]

    for i, name in enumerate(FINGERS):
        who = block[finger == i]
        end = max(far[who].max() if len(who) else 0, .8 * size)
        levels = [knuckle + f * (end - knuckle) for f in (0, .46, .74, 1)]
        made.append((name, [middle(level) + across * centre[i] for level in levels]))
        for n in who:
            weigh(n, name, levels, .07 * size)

    who = np.array(thumb[1])
    low, end = far[who].min(), far[who].max()
    ends = [at[who[far[who] <= low + .35 * (end - low)]].mean(0), at[who[far[who] >= end - .2 * (end - low)]].mean(0)]
    # Only the thumb's end stands free. Its first bone starts inside the palm, near the wrist, and the
    # ball of the thumb moves with it: hinged at the web, a thumb could only wag its tip.
    root_at = wrist + (ends[0] - wrist) * THUMB_ROOT
    tip = ends[1] + (ends[1] - ends[0]) * .15
    first = root_at + (tip - root_at) * .45
    joint = [root_at, first, root_at + (tip - root_at) * .75, tip]
    made.append(('thumb', joint))
    line = tip - root_at
    for n in np.nonzero(ok)[0]:
        t = (at[n] - root_at) @ line / (line @ line)
        if not is_thumb[n]:
            if n in skin:
                continue
            aside = np.linalg.norm(at[n] - root_at - np.clip(t, 0, 1) * line) / size
            share = np.clip((BALL_OF_THUMB - aside) / (.6 * BALL_OF_THUMB), 0, 1)
        else:
            share = 1
        bend = [np.clip(t / .35, 0, 1) * share, *(np.clip((t - f) / .12 * .5 + .5, 0, 1) for f in (.45, .75))]
        if bend[0] > 0:
            skin[n] = [(f'hand_{side}', 1 - bend[0]), (f'thumb_01_{side}', bend[0] * (1 - bend[1])),
                       (f'thumb_02_{side}', bend[0] * bend[1] * (1 - bend[2])), (f'thumb_03_{side}', bend[0] * bend[1] * bend[2])]

    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode='EDIT')
    for name, joint in made:
        parent = arm.data.edit_bones[f'hand_{side}']
        for i in range(3):
            bone = arm.data.edit_bones.new(f'{name}_0{i + 1}_{side}')
            bone.head, bone.tail, bone.parent = joint[i], joint[i + 1], parent
            parent = bone
    bpy.ops.object.mode_set(mode='OBJECT')
    for v, n in node_of.items():
        if n in skin:
            for g in list(me.vertices[v].groups):
                body.vertex_groups[g.group].remove([int(v)])
            for name, w in skin[n]:
                if w > 1e-3:
                    (body.vertex_groups.get(name) or body.vertex_groups.new(name=name)).add([int(v)], float(w), 'REPLACE')
    lengths = ' '.join(f'{n} {sum(np.linalg.norm(b - a) for a, b in zip(j, j[1:])) / size:.2f}' for n, j in made)
    return f'hand_{side}: {len(kept)} separate fingers of {len(at)} points ({loose} loose pieces); lengths as a share of the hand: {lengths}'
