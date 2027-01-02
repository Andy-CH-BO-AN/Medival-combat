#!/usr/bin/env python3
"""Makes the people of the Roman city: Models/Spectators/StreetFolk.bytes, T_StreetFolk_BaseColor.jpg and _Normal.png,
and the public in the stands of the colosseum, who are the same people: Models/Spectators/Spectators.txt.

    python3 scripts/gen-street-folk.py        needs Blender as a module (pip install bpy), numpy and Pillow

Takes the project's own character models, gives the soldier's tunic a citizen's head and has them walk, carry,
talk, sell and so on. All movement is made here, from bone directions. Whoever stands before the player is
the whole model, moved by its bones; for all others three thinned-out levels are recorded point by point.
RomanStreetFolk reads the file (little endian):

    "FOLK" int version, int figures; for each figure
      byte bones; ushort points, corners of skin, corners of cloth; bones x (float x, y, z: the joint at rest)
      points x (short x, y, z, sbyte normal x, y, z, byte bone x 4, byte weight x 4, ushort u, ushort v)
      corners x ushort
    int moves; for each move
      byte look, byte act, byte figure, byte frames; float seconds
      frames x bones x (float x, y, z: the joint; float x, y, z, w: how the bone has turned from its rest)
    int clips; for each clip
      byte look, byte act, byte level, byte frames; float seconds; ushort points, places, corners of skin, corners of cloth
      points x (ushort place, ushort u, ushort v)   the picture in 1/65535; several points can share a place
      corners x ushort                              Unity's winding, skin first, then what can be dyed
      frames x places x (short x, y, z, sbyte normal x, y, z)      in 1/12000 m and 1/127
    int bodies; for each body: the same whole model on every bone it came with, fingers too, for a soldier's skeleton to wear
      byte look, byte bones; bones x (byte letters, name); then a figure as above, no thing held

What somebody wears of the game's own weapons (his short sword and its scabbard, a guard's spear) is only a track
among the bones of a whole model, in the weapon's own axes (Z to the point, Y the edge): the game hangs the real one there.

ColosseumCrowd reads the text, for the public as it looks from afar:

    figure <name> <level> <points> <triangles> <look> <act> <when in it, 0 to 1>
    x y z  nx ny nz  r g b  d     one line a point: millimetres from the seat (or the ground, for one who stands),
                                  normal in 1/127, linear colour / 2 in 1/255, whether the dye takes there
    a b c                         one line a triangle, in Unity's winding

A figure stands on the origin and looks along +Z; what it carries is part of its mesh. Whoever sits does so SEAT high.
"""
import math
import pathlib
import struct

import bpy
import bmesh
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree
from mathutils.geometry import barycentric_transform
from PIL import Image, ImageDraw, ImageFilter

ROOT = pathlib.Path(__file__).resolve().parent.parent / "medival_combat/Assets/_Project"
CHARACTERS, OUT = ROOT / "Models/Characters", ROOT / "Models/Spectators"
LEVELS = (4000, 1000, 400)
ATLAS, BUMPS = 4096, 2048
TUNIC, STATESMAN, WOMAN, LEGIONARY = "Soldiers/RomanSoldierA", "Soldiers/RomanStatesman", "Villagers/VillagerWoman", "Soldiers/RomanInfantry"
# Where each picture goes in the atlas: left, bottom, size.
TILES = {TUNIC: (0, 0, 2048), STATESMAN: (2048, 0, 2048), WOMAN: (0, 2048, 2048), LEGIONARY: (2048, 2048, 1536), "body": (2048, 3584, 512), "mane": (2560, 3584, 512)}
HORSE = ROOT / "Models/Mounts/Horse"
HORSE_LEVELS = (4200, 700, 400)
PALETTE = {"wood": ((120, 88, 58), 0), "clay": ((176, 104, 68), 1), "sack": ((168, 146, 110), 2), "iron": ((120, 120, 122), 3), "leather": ((96, 52, 38), 4)}
# The public in the stands is the same people, merged into a few big meshes while the player is not among them:
# who, doing what, at which moment. "up" in the name says that he is on his feet.
CROWD = {"m-sit-a": ("man", "sit", 0.0), "m-sit-b": ("man", "sit", 0.42), "m-clap-a": ("man", "clap", 0.1), "m-fist-a": ("man", "fist", 0.25), "m-up-cheer": ("man", "cheer", 0.2),
         "w-sit-a": ("woman", "sit", 0.0), "w-sit-b": ("woman", "sit", 0.5), "w-clap-a": ("woman", "clap", 0.1), "w-up-cheer": ("woman", "cheer", 0.3),
         "s-sit-a": ("statesman", "sit", 0.0), "s-sit-b": ("statesman", "sit", 0.6), "s-clap-a": ("statesman", "clap", 0.1)}
CROWD_LEVELS = (1100, 440, 220)
CROWD_HEAD = 0.004
HEAD = 0.17  # the heads keep at least this share of the triangles
LOOKS = ("man", "statesman", "woman", "guard", "fighter", "horse")
ACTS = ("idle", "talk", "sit", "sell", "walk", "carry", "strike", "guard", "rest", "clap", "fist", "cheer", "draw", "run", "rage", "applaud", "orate")
SITS, BONES = ("sit", "rest", "clap", "fist"), 24  # so many bones has every figure, needed or not
FULL = ("walk", "carry", "strike", "clap", "fist", "cheer", "draw", "run", "rage", "applaud", "orate")  # too quick to leave out every other pose
ARMED = ("man", "fighter")  # a short sword at the side
WRIST = math.radians(38)  # no wrist bends further
GRIP_IN_FIST = 0.08  # from the wrist to where the fist closes
CLIPS = {
    "man": {"idle": (20, 4.2), "talk": (32, 3.6), "sit": (24, 4.4), "sell": (32, 3.8), "walk": (16, 1.08), "carry": (16, 1.12), "rest": (24, 4.6), "clap": (24, 2.2), "fist": (24, 2.6), "cheer": (24, 2.4),
            "draw": (24, 0.95), "run": (16, 0.66), "rage": (28, 2.3), "applaud": (24, 2.1)},
    "statesman": {"rest": (24, 5.0), "clap": (24, 2.8), "idle": (20, 4.6), "talk": (32, 4.0), "sit": (24, 4.8), "walk": (16, 1.16), "run": (16, 0.72), "rage": (28, 2.6), "applaud": (24, 2.8), "orate": (32, 5.6)},
    "woman": {"idle": (20, 4.0), "talk": (32, 3.4), "sell": (32, 3.6), "walk": (16, 1.04), "carry": (16, 1.10), "sit": (24, 4.6), "clap": (24, 2.4), "cheer": (24, 2.6), "run": (16, 0.62), "rage": (28, 2.2), "applaud": (24, 2.3)},
    "guard": {"guard": (20, 5.0), "walk": (16, 1.12), "run": (16, 0.68), "rage": (28, 2.4)},
    "fighter": {"idle": (20, 3.8), "sit": (24, 4.0), "strike": (24, 1.7), "draw": (24, 0.95), "run": (16, 0.64), "rage": (28, 2.1)},
    "horse": {"walk": (18, 1.25)},
}
# How far the thighs of those who sit slope, so that they sit SEAT high on a bench and REST high on a step.
SEAT, REST = 0.47, 0.387
SIT_TILT, REST_TILT = {}, {}  # found by trying, for each look
FLESH = 0.10  # what is between the hip and the seat
HEIGHT = {"man": 1.73, "statesman": 1.76, "woman": 1.63, "guard": 1.80, "fighter": 1.78}


# ---------------------------------------------------------------------------------------------- the pictures


def linear_tile(folder):
    name = folder.split("/")[-1]
    return np.asarray(Image.open(CHARACTERS / folder / f"{name}_BaseColor.png").convert("RGB"), np.float32) / 255


def blurred(a, mask, radius):
    """A mean over a box, of the marked points only."""
    def box(x):
        for axis in (0, 1):
            pad = np.concatenate([np.take(x, [0] * radius, axis), x, np.take(x, [-1] * (radius + 1), axis)], axis)
            total = np.cumsum(pad, axis)
            n = x.shape[axis]
            x = (np.take(total, np.arange(n) + 2 * radius, axis) - np.take(total, np.arange(n), axis)) / (2 * radius)
        return x
    return box(a * mask) / np.maximum(box(mask.astype(np.float32)), 1e-3)


def undyed(picture, cloth, plain):
    """Cloth without its colour, folds and wear kept: a dye multiplies it."""
    grey, striped = picture.mean(2), picture[:, :, 0] > 1.7 * picture[:, :, 1]
    if 0.02 < (striped & cloth).sum() / max(1, cloth.sum()) < 0.5:  # red stripes on something white: darker ones stay
        fold = np.zeros_like(grey)
        for part, light in ((cloth & ~striped, 1.0), (cloth & striped, 0.55)):
            fold = np.where(part, light * np.clip(grey / max(0.02, np.median(grey[part])), 0.45, 1.4), fold)
    else:
        fold = np.clip(grey / np.maximum(blurred(grey, cloth, max(8, len(grey) // 24)), 0.02), 0.45, 1.4)
    fold = np.where(plain, 1.0, fold)
    plain = np.clip(0.70 * fold ** 0.9, 0, 1)[..., None] * np.array([1.0, 0.985, 0.955])
    return np.where(cloth[..., None], plain, picture)


def padded(picture, used):
    """What no face uses takes the colour of what is next to it, so that no edge of a patch shines white from afar."""
    for radius in (3, 12, 48):
        near = blurred(picture, used[..., None] if used.ndim == 2 else used, radius)
        reached = blurred(np.ones(used.shape, np.float32), used, radius) > 0.5
        picture, used = np.where(used[..., None], picture, near), used | reached
    return picture


# ---------------------------------------------------------------------------------------------- the models


def load(folder):
    before = set(bpy.data.objects)
    name = folder.split("/")[-1]
    bpy.ops.import_scene.fbx(filepath=str(CHARACTERS / folder / f"{name}.fbx"))
    new = [o for o in bpy.data.objects if o not in before]
    rig, body = next(o for o in new if o.type == "ARMATURE"), next(o for o in new if o.type == "MESH")
    for bone in rig.pose.bones:
        bone.matrix_basis = Matrix.Identity(4)
    rig.animation_data_clear()
    bpy.context.view_layer.update()
    return rig, body


def strongest(body):
    names = {g.index: g.name for g in body.vertex_groups}
    return [names[max(v.groups, key=lambda g: g.weight).group] if len(v.groups) else "" for v in body.data.vertices]


def without(body, faces):
    """Drops these faces from the mesh."""
    b = bmesh.new()
    b.from_mesh(body.data)
    b.faces.ensure_lookup_table()
    bmesh.ops.delete(b, geom=[b.faces[i] for i in faces], context="FACES")
    b.to_mesh(body.data)
    b.free()


def face_colours(body, picture):
    uv = body.data.uv_layers.active.data
    n = picture.shape[0]
    out = []
    for p in body.data.polygons:
        at = np.mean([uv[l].uv[:] for l in p.loop_indices], axis=0)
        out.append(picture[int((1 - at[1] % 1) * (n - 1)), int(at[0] % 1 * (n - 1))])
    return np.array(out)


def bumps(folder, into, flat=None):
    """Its normal map in the same place of theirs, if it has one."""
    x, y, tile = (v * BUMPS // ATLAS for v in TILES[folder])
    name = folder.split("/")[-1]
    path = CHARACTERS / folder / f"{name}_Normal.png" if "/" in folder else HORSE / f"Horse_{folder}_Normal.png"
    if path.exists():
        picture = np.array(Image.open(path).convert("RGB").resize((tile, tile), Image.LANCZOS))
        if flat is not None:
            picture[flat] = (128, 128, 255)
        into.paste(Image.fromarray(picture), (x, BUMPS - y - tile))


def into_tile(body, folder):
    x, y, size = TILES[folder]
    for d in body.data.uv_layers.active.data:
        d.uv = ((x + (d.uv.x % 1.0) * size) / ATLAS, (y + (d.uv.y % 1.0) * size) / ATLAS)


def paint_mask(body, faces, size, wide=True):
    """Which points of the model's own picture these faces use."""
    image = Image.new("L", (size, size))
    draw = ImageDraw.Draw(image)
    uv = body.data.uv_layers.active.data
    for i in faces:
        draw.polygon([(uv[l].uv.x % 1 * size, (1 - uv[l].uv.y % 1) * size) for l in body.data.polygons[i].loop_indices], fill=255, outline=255)
    return np.asarray(image.filter(ImageFilter.MaxFilter(5) if wide else ImageFilter.MinFilter(3))) > 0


def pieces(body):
    """Which connected piece each face belongs to, faces that touch counting as connected."""
    places = {}
    at = [places.setdefault(tuple(round(c, 4) for c in v.co), len(places)) for v in body.data.vertices]
    root = list(range(len(places)))

    def find(i):
        while root[i] != i:
            root[i] = root[root[i]]
            i = root[i]
        return i
    for p in body.data.polygons:
        for v in p.vertices[1:]:
            root[find(at[v])] = find(at[p.vertices[0]])
    return np.array([find(at[p.vertices[0]]) for p in body.data.polygons])


def settled(body, cloth, rounds=6):
    """Faces go with most of their neighbours, so that no patch of skin is dyed and no patch of cloth is not."""
    places, touching = {}, {}
    at = [places.setdefault(tuple(round(c, 4) for c in v.co), len(places)) for v in body.data.vertices]
    faces = [[at[v] for v in p.vertices] for p in body.data.polygons]
    for i, f in enumerate(faces):
        for v in f:
            touching.setdefault(v, []).append(i)
    area = np.array([p.area for p in body.data.polygons])
    marked = np.zeros(len(faces))
    marked[list(cloth)] = 1
    around = [list({k for v in f for k in touching[v]}) for f in faces]
    for _ in range(rounds):
        marked = np.array([1.0 if (marked[a] * area[a]).sum() > 0.5 * area[a].sum() else 0.0 for a in around])
    return [i for i, m in enumerate(marked) if m]


def plain_bodice(body, bones, cloth):
    """She came in a shirt with buttons and breast pockets: its cloth is smoothed until nothing of them is left. Says which faces."""
    upper = {"spine", "chest", "upper_chest", "clavicle_l", "clavicle_r"}
    mesh = body.data
    places = {}
    at = np.array([places.setdefault(tuple(round(c, 3) for c in v.co), len(places)) for v in mesh.vertices])
    inside, bodice = np.zeros(len(places)), [p.index for p in mesh.polygons if p.index in cloth and bones[p.vertices[0]] in upper]
    for i in bodice:
        inside[at[list(mesh.polygons[i].vertices)]] = 1
    for p in mesh.polygons:  # not where it meets anything else
        if p.index not in cloth:
            inside[at[list(p.vertices)]] = 0
    was = np.array(list(places), float)
    faces = np.array([(*at[[mesh.polygons[i].vertices[0], a, b]],) for i in range(len(mesh.polygons)) for a, b in zip(mesh.polygons[i].vertices[1:-1], mesh.polygons[i].vertices[2:])])
    edges = np.concatenate([faces[:, [0, 1]], faces[:, [1, 2]], faces[:, [2, 0]]])
    count = np.maximum(np.bincount(np.r_[edges[:, 0], edges[:, 1]], minlength=len(was)), 1)[:, None]

    def smoothed(x, rounds=220):
        for _ in range(rounds):
            total = np.zeros_like(x)
            np.add.at(total, edges[:, 0], x[edges[:, 1]])
            np.add.at(total, edges[:, 1], x[edges[:, 0]])
            x = x + (total / count - x) * 0.5 * inside[:, None]
        return x

    def outwards(x):
        way = np.zeros_like(x)
        across = np.cross(x[faces[:, 1]] - x[faces[:, 0]], x[faces[:, 2]] - x[faces[:, 0]])
        for k in range(3):
            np.add.at(way, faces[:, k], across)
        return way / np.maximum(np.linalg.norm(way, axis=1, keepdims=True), 1e-12)
    now = smoothed(was)
    lost = smoothed(((was - now) * outwards(now)).sum(1, keepdims=True))
    now = now + outwards(now) * (np.maximum(lost, 0) + np.ptp(was) * 0.004) * smoothed(inside[:, None], 12) * inside[:, None]
    ways, way = [n.vector[:] for n in mesh.corner_normals], outwards(now)
    for i in bodice:
        for l in mesh.polygons[i].loop_indices:
            ways[l] = way[at[mesh.loops[l].vertex_index]]
    for v in mesh.vertices:
        v.co = now[at[v.index]]
    mesh.normals_split_custom_set(ways)
    mesh.update()
    return bodice


def dressed(look, atlas, bumped, done):
    """The model of a look: (rig, body), its cloth in material 1, its UVs in the atlas, its picture painted in."""
    folder = {"man": TUNIC, "fighter": TUNIC, "statesman": STATESMAN, "woman": WOMAN, "guard": LEGIONARY}[look]
    rig, body = load(folder)
    picture = linear_tile(folder)
    size = picture.shape[0]
    if folder == WOMAN:  # her eyelashes are cut out of a card, which nothing here can do
        clear = np.asarray(Image.open(CHARACTERS / folder / "VillagerWoman_BaseColor.png"))[:, :, 3:] < 128
        at = np.array([(body.matrix_world @ p.center)[:] for p in body.data.polygons])
        lash = (np.abs(at[:, 0]) < 0.065) & (at[:, 1] < -0.06) & (np.abs(at[:, 2] - 1.58) < 0.05) & (face_colours(body, picture).max(1) < 0.25)
        without(body, np.flatnonzero(lash & face_colours(body, clear)[:, 0]))
    bones = strongest(body)
    colours = face_colours(body, picture)
    most, least = colours.max(1), colours.min(1)
    dull = (most - least) / np.maximum(most, 0.05)
    trunk = {"hips", "spine", "chest", "upper_chest", "clavicle_l", "clavicle_r", "upper_leg_l", "upper_leg_r", "upper_arm_l", "upper_arm_r"}
    owner = [bones[p.vertices[0]] for p in body.data.polygons]
    if folder == TUNIC:
        cloth = [i for i, o in enumerate(owner) if (o in trunk or o == "neck") and (dull[i] < 0.27 and most[i] > 0.22 or colours[i][0] > 0.2 and colours[i][0] > 2.2 * colours[i][1])]
    elif folder == WOMAN:
        skin = lambda c: c[0] > 0.72 and c[0] > c[2] * 1.2
        piece = pieces(body)
        lost = {k for k in set(piece) if (piece == k).sum() < 400}  # her hair hangs over the shoulders in strands
        hair = {k for k in set(piece) if sum(owner[i] in ("head", "neck") for i in np.flatnonzero(piece == k)) > 0.2 * (piece == k).sum()}
        cloth = [i for i, o in enumerate(owner) if (o in trunk or o.startswith(("lower_arm", "lower_leg"))) and piece[i] not in hair and not skin(colours[i])]
    elif folder == STATESMAN:  # only the cloak
        cloth = [i for i, o in enumerate(owner) if colours[i][0] > 1.9 * colours[i][1] and colours[i][0] > 0.12 and not o.startswith(("hand", "head", "foot"))]
    else:
        cloth = []
    cloth = settled(body, cloth) if cloth else []
    if folder == WOMAN:  # what the pockets and the collar show of her is cloth too
        middle = [body.matrix_world @ p.center for p in body.data.polygons]
        shown = {"spine", "chest", "upper_chest", "clavicle_l", "clavicle_r", "upper_arm_l", "upper_arm_r"}
        cloth = sorted({*cloth, *(i for i, o in enumerate(owner) if o in shown and piece[i] not in lost and (abs(middle[i].x) > 0.085 or middle[i].z < 1.33 or middle[i].y > 0.02 and middle[i].z < 1.44))})
    plain = plain_bodice(body, bones, set(cloth)) if folder == WOMAN else []
    if folder not in done:
        done.add(folder)
        if cloth:
            picture = undyed(picture, paint_mask(body, cloth, size), paint_mask(body, plain, size))
        picture = padded(picture, paint_mask(body, range(len(body.data.polygons)), size, False))
        x, y, tile = TILES[folder]
        small = Image.fromarray((np.clip(picture, 0, 1) * 255).astype(np.uint8)).resize((tile, tile), Image.LANCZOS)
        atlas.paste(small, (x, ATLAS - y - tile))
        bumps(folder, bumped, paint_mask(body, plain, BUMPS // 2) if plain else None)
    body.data.materials.clear()
    for name in ("skin", "cloth"):
        body.data.materials.append(bpy.data.materials.new(name))
    marked = set(cloth)
    for p in body.data.polygons:
        p.material_index = 1 if p.index in marked else 0
    into_tile(body, folder)

    if folder == TUNIC:  # off with the helmet, on with the statesman's head
        other, head = load(STATESMAN)
        theirs = strongest(head)
        keep = {"head", "neck", "socket_head"}
        for p in head.data.polygons:
            p.material_index = 0
        into_tile(head, STATESMAN)
        without(head, [p.index for p in head.data.polygons if not any(theirs[v] in keep for v in p.vertices)])
        without(body, [i for i, p in enumerate(body.data.polygons) if any(bones[v] in ("head", "socket_head") for v in p.vertices)])
        piece = pieces(body)
        without(body, [i for i in range(len(piece)) if (piece == piece[i]).sum() < 60])  # what is left of the straps
        a, b = facing(rig), facing(other)
        here, there = Matrix((*a,)).transposed(), Matrix((*b,)).transposed()
        neck, their_neck = rig.data.bones["neck"].head_local, other.data.bones["neck"].head_local
        tall = lambda r: (r.matrix_world @ r.data.bones["head"].head_local - r.matrix_world @ r.data.bones["foot_l"].head_local).length
        scale = tall(rig) / tall(other) * (other.matrix_world.to_scale().x / rig.matrix_world.to_scale().x)
        turn = here @ there.inverted()
        from_head = other.matrix_world.inverted() @ head.matrix_world
        for v in head.data.vertices:
            v.co = body.matrix_world.inverted() @ rig.matrix_world @ (neck + turn @ (from_head @ v.co - their_neck) * scale * 1.03)
        head.vertex_groups.clear()
        head.vertex_groups.new(name="head").add(range(len(head.data.vertices)), 1.0, "REPLACE")
        for m in list(head.modifiers):
            head.modifiers.remove(m)
        head.parent = None
        head.matrix_world = body.matrix_world
        bpy.context.view_layer.objects.active = body
        head.data.materials.clear()
        for m in body.data.materials:
            head.data.materials.append(m)
        head.data.uv_layers.active.name = body.data.uv_layers.active.name
        for o in bpy.context.selected_objects:
            o.select_set(False)
        head.select_set(True)
        body.select_set(True)
        bpy.ops.object.join()
        bpy.data.objects.remove(other)
    return rig, body


def facing(rig):
    """The figure's own axes (left, up, forward) in the armature's space, at rest."""
    bones = rig.data.bones
    up = (bones["head"].head_local - bones["hips"].head_local).normalized()
    left = bones["upper_leg_l"].head_local - bones["upper_leg_r"].head_local
    left = (left - up * left.dot(up)).normalized()
    forward = left.cross(up)
    toe = bones["toe_l"].head_local - bones["foot_l"].head_local if "toe_l" in bones else bones["foot_l"].tail_local - bones["foot_l"].head_local
    return left, up, forward if forward.dot(toe) > 0 else -forward


# ---------------------------------------------------------------------------------------------- how they move


def swing(degrees):
    a = math.radians(degrees)
    return -math.cos(a), math.sin(a)


def smooth(t):
    t = min(1.0, max(0.0, t))
    return t * t * (3 - 2 * t)


def wave(t, *shifts):
    """Something that comes back to where it began, but not evenly."""
    return sum(math.sin(2 * math.pi * (t * k + s)) / k ** 0.7 for k, s in enumerate(shifts, 1)) / len(shifts)


def legs_apart(pose, wide=0.10, lean=0.0, front=0.0):
    for side, s in (("l", 1), ("r", -1)):
        pose[f"upper_leg_{side}"] = (s * wide - lean, -1, 0.02 + front * s)
        pose[f"lower_leg_{side}"] = (s * wide * 0.5 - lean, -1, -0.05 + front * s * 0.4)
        pose[f"foot_{side}"] = (s * 0.28, -0.32, 1)


def walking(t, brisk=1.0, skirt=False):
    pose, turn = {"spine": (0, 1, 0.05), "chest": (0, 1, 0.03), "neck": (0, 1, 0.12), "head": (0, 1, 0.02)}, {"chest": 6 * math.sin(2 * math.pi * t), "head": -4 * math.sin(2 * math.pi * t)}
    reach = (17 if skirt else 23) * brisk
    for side, s, p in (("l", 1, t % 1), ("r", -1, (t + 0.5) % 1)):
        lifted = math.sin(math.pi * min(1, max(0, (p - 0.46) / 0.5))) ** 1.5
        a = 3 + reach * math.cos(2 * math.pi * p)
        k = 5 + 52 * lifted * (0.75 if skirt else 1)
        y, z = swing(a)
        pose[f"upper_leg_{side}"] = (s * 0.03, y, z)
        y, z = swing(a - k)
        pose[f"lower_leg_{side}"] = (s * 0.01, y, z)
        # Flat on the ground, up on the toes as it leaves it, toes raised before the heel comes down.
        off = smooth((p - 0.34) / 0.16) * (1 - smooth((p - 0.6) / 0.25))
        heel = smooth((p - 0.8) / 0.18) + (1 - smooth(p / 0.08)) * (p < 0.1)
        tilt = -0.28 - 0.9 * off + 0.42 * heel
        pose[f"foot_{side}"] = (s * 0.12, tilt, 1)
        b = -2 - 17 * brisk * math.cos(2 * math.pi * p)
        y, z = swing(b)
        pose[f"upper_arm_{side}"] = (s * 0.17, y, z)
        y, z = swing(b + 16 + 9 * (1 - math.cos(2 * math.pi * p)))
        pose[f"lower_arm_{side}"] = (s * 0.02, y, z)
    return pose, turn


def running(t, skirt=False):
    """Leaning into it, knees up, elbows bent."""
    pose, turn = {"spine": (0, 1, 0.24), "chest": (0, 1, 0.26), "neck": (0, 1, 0.16), "head": (0, 1, 0.02)}, {"chest": 11 * math.sin(2 * math.pi * t), "head": -9 * math.sin(2 * math.pi * t)}
    reach = 17 if skirt else 31
    for side, s, now in (("l", 1, t % 1), ("r", -1, (t + 0.5) % 1)):
        # The foot goes back faster than it comes forward, or he would run on the spot.
        p = 0.5 * now / 0.37 if now < 0.37 else 0.5 + 0.5 * (now - 0.37) / 0.63
        lifted = max(0.0, math.sin(math.pi * min(1, max(0, (p - 0.38) / 0.56)))) ** 1.3
        a = (8 if skirt else 12) + reach * math.cos(2 * math.pi * p)
        k = 16 + (52 if skirt else 82) * lifted
        y, z = swing(a)
        pose[f"upper_leg_{side}"] = (s * 0.02, y, z)
        y, z = swing(a - k)
        pose[f"lower_leg_{side}"] = (0, y, z)
        off = smooth((p - 0.26) / 0.14) * (1 - smooth((p - 0.62) / 0.25))
        pose[f"foot_{side}"] = (s * 0.08, -0.30 - 1.3 * off + 0.25 * smooth((p - 0.8) / 0.18), 1)
        b = -14 - 38 * math.cos(2 * math.pi * now)
        y, z = swing(b)
        pose[f"upper_arm_{side}"] = (s * 0.22, y, z)
        y, z = swing(b + 82)
        pose[f"lower_arm_{side}"] = (-s * 0.18, y, z)
    return pose, turn


# The short sword at his left side, seen from the hips (left, up, forward): where its grip is, which way it points, its edge.
AT_SIDE, SITTING_AT_SIDE = ((0.185, 0.045, 0.085), (0.10, -0.86, -0.50)), ((0.20, 0.06, 0.05), (0.16, -0.34, -0.93))
BLADE = 0.55
LEAVES = (0.10, -0.12, 0.10)  # (right, up, forward) it goes this much another way than straight out of the scabbard
DRAWN = (0.34, 0.66)  # in this part of the movement it comes out


def out_of_the_fist(arm):
    """Which way a sword points from the end of this forearm (x right, y up, z forward): up, and back a little when the arm is raised."""
    x, y, z = arm
    return 0.34 * x, 0.34 * y + 0.94 * z, 0.34 * z - 0.94 * y


def closed(look, act):
    """Whose hands are fists, left and right."""
    if look == "guard":
        return act in ("run", "rage"), True
    if act not in ("draw", "run", "rage", "strike"):
        return False, False
    return act != "rage" or look not in ARMED, True


def drawing(t):
    """How far the hand is on its way to the grip, the blade out of the scabbard, and the sword up in front of him."""
    return smooth(t / DRAWN[0]), smooth((t - DRAWN[0]) / (DRAWN[1] - DRAWN[0])), smooth((t - DRAWN[1]) / (1 - DRAWN[1]))


def stance(t, w, wide=0.17):
    """Knees bent, one foot before the other, rocking."""
    pose, rock = {}, 0.05 * w(0.0, 0.4)
    for side, s in (("l", 1), ("r", -1)):
        front = 0.34 if s > 0 else -0.30
        pose[f"upper_leg_{side}"] = (s * wide, -1, front + 0.16 + rock)
        pose[f"lower_leg_{side}"] = (s * 0.06, -1, front * 0.2 - 0.30 + rock)
        pose[f"foot_{side}"] = (s * (0.14 if s > 0 else 0.5), -0.30, 1)
    pose["spine"], pose["chest"] = (0.02 * w(0.3), 1, 0.14 + 0.04 * w(0.1)), (0, 1, 0.16 + 0.05 * w(0.15, 0.5))
    pose["neck"], pose["head"] = (0, 1, 0.20), (0.03 * w(0.4), 1, 0.04 + 0.05 * w(0.2, 0.6))
    return pose


def clapping(pose, t, w, high=0.0):
    """The hands come together before the chest, or so much higher, six times over."""
    apart = 0.5 - 0.5 * math.cos(2 * math.pi * 6 * t)
    for side, s in (("l", 1), ("r", -1)):
        pose[f"upper_arm_{side}"] = (s * (0.30 + 0.10 * apart), -0.85 + high, 0.62)
        pose[f"lower_arm_{side}"] = (s * (-0.62 + 0.42 * apart), 0.62 + 0.1 * w(0.2), 0.8)


def moved(look, act, t):
    """Directions of the bones (x to the figure's left, y up, z forward), and yaw of some in degrees."""
    w = lambda *s: wave(t, *s)
    turn = {}
    if act in ("walk", "carry"):
        pose, turn = walking(t, 0.9 if look == "statesman" else 1.0, look == "woman")
        if act == "carry":
            if look == "woman":  # a jar on her head, one hand up to it
                pose["upper_arm_l"], pose["lower_arm_l"] = (0.72, 0.62, 0.05), (-0.30, 1, 0.05)
                pose["head"], pose["neck"], turn["head"] = (0, 1, 0), (0, 1, 0.05), 0
            else:  # a sack on the right shoulder
                pose["upper_arm_r"], pose["lower_arm_r"] = (-0.42, 0.35, 0.72), (0.35, 0.75, -0.42)
                pose["spine"], pose["neck"], pose["head"] = (0.10, 1, 0.08), (0.30, 1, 0.14), (0.16, 1, 0.05)
        elif look == "guard":
            pose["upper_arm_r"], pose["lower_arm_r"] = (-0.30, -1, 0.12), (-0.05, 0.12, 1)
        elif look == "statesman":  # holds the fold of his toga
            pose["upper_arm_l"], pose["lower_arm_l"] = (0.22, -1, 0.10), (-0.42, 0.18, 0.85)
        return pose, turn
    if act == "run":
        pose, turn = running(t, look in ("woman", "statesman"))
        pump = math.cos(2 * math.pi * (t + 0.5))
        if look in ARMED:  # the sword up beside his head
            pose["upper_arm_r"], pose["lower_arm_r"] = (-0.62, -0.62 + 0.10 * pump, 0.02 + 0.22 * pump), (0.02, 0.62 + 0.08 * pump, 0.78)
        elif look == "guard":  # the spear level at his hip
            pose["upper_arm_r"], pose["lower_arm_r"] = (-0.34, -1, -0.50 + 0.14 * pump), (0.05, -0.20, 1)
        elif look == "statesman":  # the cloak gathered up
            pose["upper_arm_l"], pose["lower_arm_l"] = (0.26, -1, 0.14), (-0.42, 0.05, 0.85)
        return pose, turn
    if act == "rage":
        pose = stance(t, w)
        shake = math.sin(2 * math.pi * 5 * t) * smooth(1.8 * math.sin(2 * math.pi * (t + 0.05)))
        if look in ARMED:
            pose["upper_arm_r"], pose["lower_arm_r"] = (-0.62, -0.62 + 0.30 * abs(shake), 0.22 + 0.10 * w(0.2)), (0.10, 0.50 + 0.28 * shake, 0.86)
            pose["upper_arm_l"], pose["lower_arm_l"] = (0.34, -0.80, 0.62 + 0.10 * w(0.5)), (-0.28, 0.42 + 0.12 * w(0.3, 0.7), 0.86)
        elif look == "guard":
            jab = smooth(2.2 * math.sin(2 * math.pi * 2 * t) - 1.1)
            pose["upper_arm_r"], pose["lower_arm_r"] = (-0.36, -1, -0.30 + 0.75 * jab), (0.06, -0.12 + 0.10 * jab, 1)
            pose["upper_arm_l"], pose["lower_arm_l"] = (0.32, -0.85, 0.50), (-0.34, 0.25, 0.90)
        else:  # fists
            for side, s in (("l", 1), ("r", -1)):
                mine = shake if s < 0 else 0.4 * w(0.1, 0.4)
                pose[f"upper_arm_{side}"] = (s * 0.34, -0.72 + (0.95 * smooth(1.8 * math.sin(2 * math.pi * (t + 0.05))) if s < 0 else 0), 0.52 + 0.08 * mine)
                pose[f"lower_arm_{side}"] = (s * -0.16, 0.92, 0.42 + 0.30 * mine)
        return pose, {"chest": 9 * w(0.0, 0.3), "head": 6 * w(0.5)}
    if act == "draw":
        there, out, up = drawing(t)
        begin, end = {"spine": (0, 1, 0.02), "chest": (0, 1, 0.01), "neck": (0, 1, 0.12), "head": (0, 1, 0.0)}, moved(look, "rage", 0.0)
        legs_apart(begin, 0.10)
        begin["upper_arm_l"], begin["lower_arm_l"] = (0.16, -1, 0.04), (0.05, -1, 0.28)
        begin["upper_arm_r"], begin["lower_arm_r"] = (-0.16, -1, 0.04), (-0.05, -1, 0.28)
        mix = lambda a, b, k: tuple(x + (y - x) * k for x, y in zip(a, b))
        pose = {name: mix(way, end[0][name], smooth(t * 1.25)) for name, way in begin.items()}
        # The left hand holds the scabbard while the right one draws.
        hold = there * (1 - up)
        pose["upper_arm_l"], pose["lower_arm_l"] = mix(pose["upper_arm_l"], (0.42, -1, -0.10), hold), mix(pose["lower_arm_l"], (-0.42, -0.62, 0.50), hold)
        pose["reach"] = (t, there, out, up)
        bow = math.sin(math.pi * min(1, t / 0.7))
        return pose, {"chest": 20 * bow * (1 - out) - 12 * out * (1 - up) + end[1]["chest"] * up, "head": -14 * bow * (1 - out)}
    pose = {"spine": (0, 1, 0.02), "chest": (0, 1, 0.01), "neck": (0, 1, 0.12), "head": (0, 1, 0.0)}
    if act == "idle":
        lean = 0.05 + 0.02 * w(0.1)
        legs_apart(pose, 0.09, -lean)
        pose["upper_leg_l"], pose["lower_leg_l"] = (0.16 + lean, -1, 0.10), (0.05 + lean, -1, -0.10)
        pose["spine"] = (-0.06 + 0.02 * w(0.0), 1, 0.02 + 0.01 * w(0.3))
        pose["upper_arm_r"], pose["lower_arm_r"] = (-0.45, -1, -0.12), (0.50, -0.35, 0.55)  # on the hip
        pose["upper_arm_l"], pose["lower_arm_l"] = (0.16, -1, 0.04 + 0.05 * w(0.2, 0.7)), (0.05, -1, 0.28 + 0.1 * w(0.4))
        turn = {"head": 24 * w(0.0, 0.35), "chest": 4 * w(0.1)}
        if look == "woman":
            pose["upper_arm_r"], pose["lower_arm_r"] = (-0.14, -1, 0.12), (0.62, -0.25, 0.75)
            pose["upper_arm_l"], pose["lower_arm_l"] = (0.14, -1, 0.12), (-0.62, -0.32, 0.72)
    elif act == "talk":
        legs_apart(pose, 0.10, 0.03 * w(0.2))
        rise = 0.5 + 0.5 * w(0.0, 0.3, 0.65)
        pose["upper_arm_r"] = (-0.24 - 0.10 * rise, -1, 0.30 + 0.25 * rise)
        pose["lower_arm_r"] = (0.15 + 0.35 * w(0.15, 0.5), 0.05 + 0.75 * rise, 0.9)
        other = 0.5 + 0.5 * w(0.55, 0.1)
        pose["upper_arm_l"] = (0.20, -1, 0.12 + 0.25 * other)
        pose["lower_arm_l"] = (-0.25 + 0.2 * w(0.7), -0.55 + 0.85 * other, 0.85)
        pose["neck"], pose["head"] = (0.03 * w(0.2), 1, 0.14), (0.08 * w(0.4, 0.8), 1, 0.05 + 0.08 * w(0.0, 0.2, 0.5))
        pose["spine"] = (0.03 * w(0.3), 1, 0.04 + 0.03 * w(0.6))
        turn = {"head": 9 * w(0.6, 0.2), "chest": 7 * w(0.1, 0.45)}
    elif act == "sell":
        legs_apart(pose, 0.12, 0.04 * w(0.0))
        call = smooth((math.sin(2 * math.pi * t) + 0.25) * 1.2)
        pose["spine"], pose["chest"] = (0, 1, 0.16 - 0.08 * call), (0, 1, 0.14 - 0.10 * call)
        pose["upper_arm_r"] = (-0.35 - 0.30 * call, -1 + 0.75 * call, 0.55 + 0.15 * call)
        pose["lower_arm_r"] = (0.05 - 0.25 * call, -0.35 + 1.15 * call, 1)
        pose["upper_arm_l"], pose["lower_arm_l"] = (0.24, -1, 0.42 + 0.08 * w(0.3)), (-0.10 + 0.25 * w(0.1, 0.4), -0.35, 1)
        pose["head"] = (0, 1, 0.12 - 0.12 * call)
        turn = {"head": 26 * w(0.2, 0.55), "chest": 14 * w(0.15)}
    elif act in SITS:
        for side, s in (("l", 1), ("r", -1)):
            if act != "rest":  # on a bench, back straight, hands on the knees
                pose[f"upper_leg_{side}"], pose[f"lower_leg_{side}"], pose[f"foot_{side}"] = (s * (0.09 if look == "woman" else 0.20), SIT_TILT[look], 1), (s * 0.05, -1, 0.08 + 0.06 * s), (s * 0.2, -0.32, 1)
                pose[f"upper_arm_{side}"], pose[f"lower_arm_{side}"] = (s * 0.24, -1, 0.30), (s * -0.08, -0.40, 1)
            else:  # on a step, feet two steps lower, leaning on the knees
                pose[f"upper_leg_{side}"], pose[f"lower_leg_{side}"], pose[f"foot_{side}"] = (s * 0.24, REST_TILT[look], 1), (s * 0.04, -1, 0.50 + 0.07 * s), (s * 0.2, -0.32, 1)
                pose[f"upper_arm_{side}"], pose[f"lower_arm_{side}"] = (s * 0.18, -1, 0.42), (s * -0.42, -0.10, 1)
        lean = 0.42 if act == "rest" else 0.18 if act == "sit" else 0.08
        pose["spine"], pose["chest"] = (0.02 * w(0.2), 1, lean - 0.02 + 0.05 * w(0.0)), (0, 1, lean + 0.02 + 0.05 * w(0.1))
        rise = smooth(1.6 * math.sin(2 * math.pi * (t + 0.1)) - 0.3)
        if act == "clap":
            clapping(pose, t, w)
        elif act == "fist":
            shake = math.sin(2 * math.pi * 4 * t)
            pose["upper_arm_r"], pose["lower_arm_r"] = (-0.50, 0.85 + 0.12 * shake, 0.35 + 0.15 * shake), (0.10, 1, 0.20 + 0.45 * shake)
        elif act == "sit":
            pose["lower_arm_r"] = (0.10 + 0.15 * rise, -0.40 + 1.1 * rise, 1)
        else:
            pose["lower_arm_r"] = (0.40 - 0.15 * rise, -0.10 + 0.5 * rise, 1)
        pose["neck"], pose["head"] = (0, 1, 0.12 + 0.3 * (lean > 0.3)), (0.06 * w(0.3), 1, 0.02 + 0.05 * w(0.0, 0.4))
        turn = {"head": 24 * w(0.05, 0.4), "chest": 6 * w(0.3)}
    elif act == "cheer":
        legs_apart(pose, 0.11, 0.03 * w(0.0))
        shake = math.sin(2 * math.pi * 4 * t)
        for side, s in (("l", 1), ("r", -1)):
            pose[f"upper_arm_{side}"] = (s * (0.55 - 0.08 * shake), 0.9, 0.25 + 0.1 * w(0.3))
            pose[f"lower_arm_{side}"] = (s * (0.12 + 0.10 * shake), 1, 0.15 + 0.12 * shake)
        turn = {"head": 14 * w(0.1, 0.4), "chest": 5 * w(0.2)}
    elif act == "applaud":  # the same as on his seat, but on his feet and leaning towards what he claps for
        legs_apart(pose, 0.10, 0.03 * w(0.0))
        pose["spine"], pose["chest"] = (0.03 * w(0.2), 1, 0.05 + 0.03 * w(0.5)), (0, 1, 0.07 + 0.03 * w(0.1))
        clapping(pose, t, w, 0.12)
        turn = {"head": 16 * w(0.05, 0.4), "chest": 6 * w(0.3)}
    elif act == "orate":  # the left arm holds the toga; the right one goes up over the heads before him, and comes down on every point
        legs_apart(pose, 0.11, 0.03 * w(0.1))
        rise = smooth(1.3 * math.sin(2 * math.pi * t) + 0.45)
        beat = rise * math.sin(2 * math.pi * 4 * t)
        pose["upper_arm_r"] = (-0.34 - 0.16 * rise, -0.95 + 1.25 * rise + 0.10 * beat, 0.42 + 0.35 * rise)
        pose["lower_arm_r"] = (0.16 - 0.26 * rise, 0.20 + 0.75 * rise + 0.14 * beat, 0.90 - 0.25 * rise)
        pose["upper_arm_l"], pose["lower_arm_l"] = (0.22, -1, 0.10 + 0.04 * w(0.3)), (-0.42, 0.18 + 0.05 * w(0.6), 0.85)
        pose["spine"], pose["chest"] = (0.02 * w(0.3), 1, 0.05 - 0.06 * rise), (0, 1, 0.05 - 0.05 * rise)
        pose["neck"], pose["head"] = (0, 1, 0.12), (0.04 * w(0.4), 1, 0.05 - 0.05 * rise + 0.03 * beat)
        turn = {"head": 20 * w(0.15, 0.5), "chest": 10 * w(0.2)}
    elif act == "guard":
        legs_apart(pose, 0.12)
        pose["upper_arm_r"], pose["lower_arm_r"] = (-0.42, -1, 0.10), (-0.10, 0.05, 1)
        pose["upper_arm_l"], pose["lower_arm_l"] = (0.20, -1, -0.02), (0.02, -1, 0.22)
        pose["spine"] = (0.012 * w(0.0), 1, 0.0)
        turn = {"head": 34 * w(0.0, 0.3)}
    elif act == "strike":
        # Draws the sword back over the shoulder, cuts down at the post, recovers behind his shield.
        back, cut = smooth(t / 0.34) * (1 - smooth((t - 0.36) / 0.14)), smooth((t - 0.36) / 0.14) * (1 - smooth((t - 0.58) / 0.36))
        for side, s in (("l", 1), ("r", -1)):
            front = 0.42 if s > 0 else -0.36
            pose[f"upper_leg_{side}"] = (s * 0.16, -1, front + 0.18 + (0.16 * cut if s > 0 else 0))
            pose[f"lower_leg_{side}"] = (s * 0.05, -1, front * 0.2 - 0.32 + (0.08 * cut if s > 0 else -0.1 * cut))
            pose[f"foot_{side}"] = (s * (0.12 if s > 0 else 0.55), -0.30, 1)
        pose["spine"], pose["chest"] = (0, 1, 0.12 + 0.18 * cut - 0.06 * back), (0, 1, 0.10 + 0.16 * cut)
        pose["upper_arm_r"] = (-0.45 - 0.25 * back + 0.35 * cut, -0.75 + 1.25 * back + 0.45 * cut, 0.45 - 0.55 * back + 0.75 * cut)
        pose["lower_arm_r"] = (0.10 + 0.05 * back, 0.55 + 0.45 * back - 0.75 * cut, 0.85 - 1.1 * back + 0.3 * cut)
        pose["upper_arm_l"], pose["lower_arm_l"] = (0.34, -0.85, 0.65), (-0.62, 0.12 - 0.15 * cut, 0.72)
        turn = {"chest": -28 * back + 24 * cut, "head": 14 * back - 12 * cut}
    return pose, turn


# ---------------------------------------------------------------------------------------------- what they hold


def tube(profile, sides, part):
    """A turned shape round the y axis: (radius, height) from below."""
    points = [(r * math.cos(2 * math.pi * i / sides), y, r * math.sin(2 * math.pi * i / sides)) for r, y in profile for i in range(sides)]
    faces = []
    for k in range(len(profile) - 1):
        for i in range(sides):
            a, b, c, d = k * sides + i, k * sides + (i + 1) % sides, (k + 1) * sides + (i + 1) % sides, (k + 1) * sides + i
            faces += [(a, d, c), (a, c, b)]
    return np.array(points), faces, part


def slab(size, middle=(0, 0, 0), part="wood"):
    x, y, z = (s / 2 for s in size)
    points, faces = [], []
    for axis in range(3):
        for s in (-1, 1):
            u, v = (axis + 1) % 3, (axis + 2) % 3
            half = (x, y, z)
            first = len(points)
            for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
                p = [0, 0, 0]
                p[axis], p[u], p[v] = s * half[axis], a * half[u], b * half[v]
                points.append([p[i] + middle[i] for i in range(3)])
            faces += [(first, first + 1, first + 2), (first, first + 2, first + 3)] if s < 0 else [(first, first + 2, first + 1), (first, first + 3, first + 2)]
    return np.array(points), faces, part


def joined(*shapes):
    """Several shapes as one."""
    points, faces = [], []
    for shape in shapes:
        faces += [tuple(i + sum(len(p) for p in points) for i in f) for f in shape[1]]
        points.append(shape[0])
    return np.concatenate(points), faces, shapes[0][2]


def lying(shape):
    """What was made upright, along z."""
    points, faces, part = shape
    return np.stack([points[:, 0], -points[:, 2], points[:, 1]], 1), faces, part


def framed(way, edge):
    """Axes with z along the first and y as near as can be to the second."""
    z = np.array(way, float) / np.linalg.norm(way)
    x = np.cross(np.array(edge, float), z)
    x /= np.linalg.norm(x)
    return np.stack([x, np.cross(z, x), z], 1)


def between(a, b, k):
    """A turning on its way from one to another."""
    return np.array(Matrix(a.tolist()).to_quaternion().slerp(Matrix(b.tolist()).to_quaternion(), k).to_matrix())


def worn(look, act, level):
    """The game's own weapons on somebody: only a track in a whole model, a plain shape in the others. In the weapon's axes."""
    fist = lambda j: (j["hand_r"] - j["lower_arm_r"]) / np.linalg.norm(j["hand_r"] - j["lower_arm_r"])
    if look == "guard":
        shaft, point = lying(tube([(0.016, -0.85), (0.016, 1.0)], (7, 5, 4)[level], "wood")), lying(tube([(0.018, 0.97), (0.034, 1.07), (0.001, 1.35)], 4, "iron"))

        def spear(j):
            if act in ("run", "rage"):
                return j["hand_r"] + fist(j) * GRIP_IN_FIST, framed((0.05, 0.08, 1.0), (0, 1, 0))
            return np.array((j["hand_r"][0], 0.86, j["hand_r"][2] + 0.05)), framed((-0.02, 1, 0.04), (0, 0, 1))
        return [(*shaft, spear, True), (*point, spear, True)]
    if look not in ARMED:
        return []
    if level < 2:
        ring = lambda z, wide, thick: [(0, wide, z), (-thick, 0, z), (0, -wide, z), (thick, 0, z)]
        blade = np.array(ring(0.06, 0.025, 0.005) + ring(0.47, 0.024, 0.004) + ring(0.60, 0.001, 0.001)), [f for k in (0, 4) for i in range(4) for f in ((k + i, k + (i + 1) % 4 + 4, k + i + 4), (k + i, k + (i + 1) % 4, k + (i + 1) % 4 + 4))], "iron"
        hilt = joined(slab((0.036, 0.070, 0.022), (0, 0, 0.055), "wood"), slab((0.022, 0.026, 0.09), (0, 0, 0), "wood"), slab((0.042, 0.054, 0.046), (0, 0, -0.074), "wood"))
        sword = [blade, hilt]
        sheath = joined(slab((0.022, 0.064, 0.42), (0, 0, 0.285), "leather"), slab((0.020, 0.040, 0.13), (0, 0, 0.555), "leather"))
    else:
        sword, sheath = [slab((0.016, 0.044, 0.68), (0, 0, 0.26), "iron")], slab((0.026, 0.064, 0.55), (0, 0, 0.35), "leather")

    def at_side(j):
        (x, y, z), (a, b, c) = SITTING_AT_SIDE if act in SITS else AT_SIDE
        turn = j["hips_turn"]
        return j["hips"] + turn @ np.array((-x, y, z)), framed(turn @ np.array((-a, b, c)), turn @ np.array((0.0, -c, b)))

    def in_hand(j):
        way = np.array(out_of_the_fist(fist(j)))
        return j["hand_r"] + fist(j) * GRIP_IN_FIST, framed(way, np.cross((1.0, 0, 0), way))

    def drawn(j):
        if act in ("run", "rage", "strike"):
            return in_hand(j)
        at, axes = at_side(j)
        if act != "draw":
            return at, axes
        _, out, up = drawing(j["moment"])
        if up > 0:
            there, wanted = in_hand(j)
            return there, between(axes, wanted, up)
        return at - axes[:, 2] * BLADE * out + j["hips_turn"] @ np.array(LEAVES) * out ** 2, axes
    return [(*sheath, at_side, True)] + [(*piece, drawn, True) for piece in sword]


def held(look, act, level):
    """[(points, faces, colour, where, worn)] with where(joints) giving the place and axes (3 x 3 columns) in the figure's own space."""
    return worn(look, act, level) + [(*thing, False) for thing in carried(look, act, level)]


def carried(look, act, level):
    sides = (10, 7, 4)[level]
    up = np.array((0.0, 1.0, 0.0))

    def upright(at, lean=(0, 0, 0)):
        y = up + np.array(lean)
        y /= np.linalg.norm(y)
        x = np.cross(y, (0, 0, 1.0))
        x /= np.linalg.norm(x)
        return at, np.stack([x, y, np.cross(x, y)], 1)

    if act == "carry" and look == "woman":
        jar = tube([(0.05, 0), (0.12, 0.10), (0.145, 0.22), (0.10, 0.34), (0.05, 0.39), (0.075, 0.45)], sides, "clay")
        return [(*jar, lambda j: upright(j["crown"] + np.array((0, -0.015, 0))))]
    if act == "carry":
        sack = tube([(0.02, -0.27), (0.12, -0.24), (0.165, -0.1), (0.17, 0.06), (0.13, 0.22), (0.05, 0.27), (0.07, 0.33)], sides, "sack")

        def across(j):
            y = np.array((-0.22, 0.12, -1.0))
            y /= np.linalg.norm(y)
            x = np.cross(y, up)
            x /= np.linalg.norm(x)
            return j["upper_arm_r"] + np.array((-0.02, 0.20, -0.02)), np.stack([x, y, np.cross(x, y)], 1)
        return [(*sack, across)]
    if act == "strike":
        def shield(j):
            middle = (j["hand_l"] * 0.6 + j["lower_arm_l"] * 0.4) + np.array((-0.0, 0.0, 0.09))
            z = np.array((0.18, 0.05, 1.0))
            z /= np.linalg.norm(z)
            x = np.cross(up, z)
            x /= np.linalg.norm(x)
            return middle, np.stack([x, np.cross(z, x), z], 1)
        return [(*slab((0.44, 0.72, 0.03), part="leather"), shield), (*slab((0.14, 0.14, 0.05), (0, 0, 0.03), "iron"), shield)]
    return []


# ---------------------------------------------------------------------------------------------- recording


def aim(rig, name, way):
    bone = rig.pose.bones.get(name)
    if bone is None:
        return
    stem, side = (name[:-2], name[-2:]) if name[-2:] in ("_l", "_r") else (name, "")
    child = {"upper_leg": "lower_leg", "lower_leg": "foot", "foot": "toe", "upper_arm": "lower_arm", "lower_arm": "hand", "spine": "chest", "chest": "neck", "neck": "head"}.get(stem)
    end = rig.pose.bones.get(f"{child}{side}") if child else None
    now = ((end.head if end else bone.tail) - bone.head).normalized()
    turn = now.rotation_difference(way.normalized()).to_matrix().to_4x4()
    at = Matrix.Translation(bone.head)
    bone.matrix = at @ turn @ at.inverted() @ bone.matrix
    bpy.context.view_layer.update()


ORDER = ("hips", "spine", "chest", "neck", "head", "upper_leg_l", "upper_leg_r", "lower_leg_l", "lower_leg_r", "foot_l", "foot_r", "upper_arm_l", "upper_arm_r", "lower_arm_l", "lower_arm_r")


def reached(rig, axes, unit, moment, there, out, up_in_front):
    """The ways of the right arm's bones with the hand at the sword's grip; unit is a metre in the armature's space."""
    left, up, forward = axes
    hips = rig.pose.bones["hips"]
    turn = hips.matrix.to_3x3() @ rig.data.bones["hips"].matrix_local.to_3x3().inverted()
    inside = lambda v: left * v[0] + up * v[1] + forward * v[2]
    (place, way), upper, lower = AT_SIDE, rig.pose.bones["upper_arm_r"], rig.pose.bones["lower_arm_r"]
    grip = hips.head + turn @ (inside(place) - inside(way).normalized() * BLADE * out + inside((-LEAVES[0], *LEAVES[1:])) * out ** 2) * unit
    shoulder, long1 = upper.head.copy(), (lower.head - upper.head).length
    long2 = (rig.pose.bones["hand_r"].head - lower.head).length + GRIP_IN_FIST * unit
    to = grip - shoulder
    far = min(to.length, (long1 + long2) * 0.995)
    to.normalize()
    aside = inside((-0.55, -0.65, -0.45))
    aside = (aside - to * aside.dot(to)).normalized()
    along = (long1 ** 2 - long2 ** 2 + far ** 2) / (2 * far)
    elbow = shoulder + to * along + aside * math.sqrt(max(0.0, long1 ** 2 - along ** 2))
    return elbow - shoulder, shoulder + to * far - elbow


def gripped(rig, axes, along):
    """Turns the right hand so that the thumb's side of the fist looks along the haft (x right, y up, z forward), as far as a wrist bends."""
    left, up, forward = axes
    rest, pose = rig.data.bones, rig.pose.bones
    haft = (left * -along[0] + up * along[1] + forward * along[2]).normalized()
    arm = (pose["hand_r"].head - pose["lower_arm_r"].head).normalized()
    out = arm - haft * arm.dot(haft)
    out = out.normalized() if out.length > 1e-3 else forward
    bend = arm.angle(out)
    if bend > WRIST:
        out = arm.slerp(out, WRIST / bend)
    side = (haft - out * haft.dot(out)).normalized()
    fingers = (rest["middle_01_r"].head_local - rest["hand_r"].head_local).normalized()
    thumb = rest["index_01_r"].head_local - rest["pinky_01_r"].head_local
    thumb = (thumb - fingers * thumb.dot(fingers)).normalized()
    frame = lambda a, b: Matrix((a, b, a.cross(b))).transposed()
    turn = frame(out, side) @ frame(fingers, thumb).inverted()
    hand = pose["hand_r"]
    hand.matrix = Matrix.Translation(hand.head) @ (turn @ rest["hand_r"].matrix_local.to_3x3()).to_4x4()
    bpy.context.view_layer.update()


def set_pose(rig, axes, pose, turn, unit=1.0):
    left, up, forward = axes
    by_hand = {}
    for bone in rig.pose.bones:
        bone.matrix_basis = Matrix.Identity(4)
    bpy.context.view_layer.update()
    for name in ORDER:
        if name == "head" and name in pose:  # its own direction is not what the bone's tail says
            x, y, z = pose[name]
            bone = rig.pose.bones["head"]
            tilt = up.rotation_difference((left * x + up * y + forward * z).normalized()).to_matrix().to_4x4()
            # Undo what the neck did, so that the face looks ahead.
            at = Matrix.Translation(bone.head)
            rest = rig.data.bones["head"].matrix_local.to_3x3().to_4x4()
            bone.matrix = at @ tilt @ rest
            bpy.context.view_layer.update()
        elif name in pose:
            x, y, z = pose[name]
            way = left * x + up * y + forward * z
            if name == "upper_arm_r" and "reach" in pose:
                by_hand["upper_arm_r"], by_hand["lower_arm_r"] = reached(rig, axes, unit, *pose["reach"])
            if name in by_hand:
                _, there, _, in_front = pose["reach"]
                k = there * (1 - in_front)
                way = way.normalized() * (1 - k) + by_hand[name].normalized() * k
            aim(rig, name, way)
        if name in turn:
            bone = rig.pose.bones[name]
            at = Matrix.Translation(bone.head)
            bone.matrix = at @ Matrix.Rotation(math.radians(-turn[name]), 4, up) @ at.inverted() @ bone.matrix
            bpy.context.view_layer.update()


def whole(body):
    """The model as it is."""
    for m in list(body.modifiers):
        body.modifiers.remove(m)
    return read(body, body.data, True)


def thinned(body, triangles, was=None):
    """The figure's mesh with about so many triangles."""
    for m in list(body.modifiers):
        body.modifiers.remove(m)
    # The models come apart at every seam of their picture: sewn up first, or they fray as they are thinned out.
    b = bmesh.new()
    b.from_mesh(body.data)
    size = max(max(v.co[i] for v in b.verts) - min(v.co[i] for v in b.verts) for i in range(3))
    bmesh.ops.remove_doubles(b, verts=b.verts, dist=size * 1e-4)
    b.to_mesh(body.data)
    b.free()
    names = {g.index: g.name for g in body.vertex_groups}
    fine = body.vertex_groups.get("fine") or body.vertex_groups.new(name="fine")
    for v in body.data.vertices:  # the head keeps more than its share
        fine.add([v.index], 0.5 if sum(g.weight for g in v.groups if names.get(g.group) in ("head", "neck")) > 0.5 else 1.0, "REPLACE")
    thin = body.modifiers.new("thin", "DECIMATE")
    thin.vertex_group, thin.use_collapse_triangulate = "fine", True
    thin.ratio = min(1.0, triangles / sum(len(p.vertices) - 2 for p in body.data.polygons))
    for dear in (0.0, 0.004, 0.008, 0.016, 0.03, 0.06, 0.12, 0.25):
        thin.vertex_group_factor = size * dear
        bpy.context.view_layer.update()
        mesh = bpy.data.meshes.new_from_object(body.evaluated_get(bpy.context.evaluated_depsgraph_get()))
        marked = [sum(g.weight for g in v.groups if names.get(g.group) in ("head", "neck")) > 0.5 for v in mesh.vertices]
        if not any(marked) or sum(all(marked[v] for v in p.vertices) for p in mesh.polygons) >= HEAD * len(mesh.polygons):
            break
    if was is not None:
        repainted(mesh, was)
    return read(body, mesh, False)


def patches(mesh):
    """The model's picture lies on it in patches: one tree to look things up in for each, and which one a place belongs to."""
    mesh.calc_loop_triangles()
    uv = mesh.uv_layers.active.data
    root = {}

    def find(i):
        while root.setdefault(i, i) != i:
            root[i] = root[root[i]]
            i = root[i]
        return i
    key = lambda v, l: (*(round(c, 4) for c in mesh.vertices[v].co), round(uv[l].uv.x, 4), round(uv[l].uv.y, 4))
    tris = [([key(v, l) for v, l in zip(t.vertices, t.loops)], t) for t in mesh.loop_triangles]
    for keys, _ in tris:
        for k in keys[1:]:
            root[find(k)] = find(keys[0])
    parts = {}
    for keys, t in tris:
        parts.setdefault((find(keys[0]), t.material_index), []).append(([mesh.vertices[v].co.copy() for v in t.vertices], [uv[l].uv.to_3d() for l in t.loops]))
    corners = [(at, u, part) for part, group in parts.items() for at, u in group]
    tree = lambda group: BVHTree.FromPolygons([p for at, *_ in group for p in at], [(i * 3, i * 3 + 1, i * 3 + 2) for i in range(len(group))])
    return tree(corners), corners, {part: (tree(group), group) for part, group in parts.items()}


def repainted(mesh, was):
    """Thinning smears the picture over the edges of its patches: every triangle gets the picture of one patch, the one it lies on."""
    everything, corners, parts = was
    mesh.calc_loop_triangles()
    uv = mesh.uv_layers.active.data
    for p in mesh.polygons:
        at = [mesh.vertices[v].co for v in p.vertices]
        _, _, i, _ = everything.find_nearest(sum(at, Vector()) / len(at))
        part = corners[i][2]
        tree, group = parts[part]
        p.material_index = part[1]
        for l, co in zip(p.loop_indices, at):
            near, _, k, _ = tree.find_nearest(co)
            (a, b, c), (ua, ub, uc) = group[k]
            u = barycentric_transform(near, a, b, c, ua, ub, uc)
            uv[l].uv = (u.x, u.y)


def read(body, mesh, creased):
    """Rest points and normals, the bones each hangs on, the points as they are drawn (place, picture) and Unity's corners."""
    mesh.calc_loop_triangles()
    uv, ways = mesh.uv_layers.active.data, mesh.corner_normals
    places, seen, at, normals, points, corners = {}, {}, [], [], [], ([], [])
    for tri in mesh.loop_triangles:
        for k in (0, 2, 1):
            v, l = tri.vertices[k], tri.loops[k]
            way = ways[l].vector if creased else mesh.vertex_normals[v].vector
            place = places.setdefault((v, *(round(c, 1) for c in way)) if creased else v, len(places))
            if place == len(at):
                at.append(v)
                normals.append(way[:])
            key = (place, round(uv[l].uv.x, 5), round(uv[l].uv.y, 5))
            if key not in seen:
                seen[key] = len(points)
                points.append(key)
            corners[tri.material_index].append(seen[key])
    names = {g.index: g.name for g in body.vertex_groups}
    hangs = [[(names[g.group], g.weight) for g in mesh.vertices[v].groups if g.weight > 0.01] for v in at]
    rest = np.array([mesh.vertices[v].co[:] for v in at])
    return rest, np.array(normals), hangs, np.array([p[0] for p in points]), [(p[1], p[2]) for p in points], corners


def horse(atlas, bumped):
    """The horse without its saddle, in the harness of its walk."""
    bpy.ops.import_scene.fbx(filepath=str(HORSE / "Horse.fbx"))
    rig = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    body = next(o for o in bpy.data.objects if o.name == "Horse_LOD1")
    parts = ["mane" if "mane" in m.name.lower() else "saddle" if "saddle" in m.name.lower() else "body" for m in body.data.materials]
    uv = body.data.uv_layers.active.data
    for p in body.data.polygons:
        x, y, size = TILES["mane" if parts[p.material_index] == "mane" else "body"]
        for l in p.loop_indices:
            uv[l].uv = ((x + (uv[l].uv.x % 1.0) * size) / ATLAS, (y + (uv[l].uv.y % 1.0) * size) / ATLAS)
    without(body, [p.index for p in body.data.polygons if parts[p.material_index] == "saddle"])
    for name in ("body", "mane"):
        x, y, size = TILES[name]
        atlas.paste(Image.open(HORSE / f"Horse_{name}_BaseColor.png").convert("RGB").resize((size, size), Image.LANCZOS), (x, ATLAS - y - size))
        bumps(name, bumped)
    for p in body.data.polygons:
        p.material_index = 0
    rig.animation_data_create()
    action = next(a for a in bpy.data.actions if a.name.endswith("walk"))
    rig.animation_data.action = action
    if action.slots:
        rig.animation_data.action_slot = action.slots[0]
    return rig, body, action


def hangs_on(hangs, order):
    """What the points hang on, as a table of points by bones."""
    weights = np.zeros((len(hangs), len(order)), np.float32)
    for v, on in enumerate(hangs):
        for name, w in on:
            if name in order:
                weights[v, order.index(name)] += w
        if weights[v].sum() < 1e-4:
            weights[v, 0] = 1
    return weights / weights.sum(1, keepdims=True)


def seated(p, weights, order, hip, knee):
    """
    Clothes for sitting: a skirt goes along with the thighs and shins, and lies on them, instead of tearing
    between them; a long cloak ends on the seat. hip and knee are where the joints are at rest.
    """
    p, weights = p.copy(), weights.copy()
    smoothly = lambda x: np.clip(x, 0, 1) ** 2 * (3 - 2 * np.clip(x, 0, 1))
    on = lambda *names: weights[:, [i for i, n in enumerate(order) if n.startswith(names)]].sum(1)
    limbs, legs = on("lower_leg", "foot", "toe", "hand", "lower_arm"), on("upper_leg", "lower_leg")
    skirt = (on("hips", "spine", "skirt", "root") > 0.12) & (limbs < 0.5) | (legs > 0.1) & (np.hypot(np.abs(p[:, 0]) - abs(hip[0]), p[:, 2] - hip[2]) > 0.115) & (on("foot", "toe") < 0.1)
    below = smoothly((hip[1] + 0.05 - p[:, 1]) / 0.13) * skirt
    shin = smoothly((knee[1] + 0.07 - p[:, 1]) / 0.14)
    left = np.clip(0.5 - p[:, 0] / 0.14, 0, 1)  # his left is where x is less than nothing
    aim = np.zeros_like(weights)
    for bone, share in (("upper_leg", 1 - shin), ("lower_leg", shin)):
        aim[:, order.index(f"{bone}_l")], aim[:, order.index(f"{bone}_r")] = left * share, (1 - left) * share
    weights = weights * (1 - below)[:, None] + aim * below[:, None]
    away = p[:, 2] - hip[2]
    close = np.sign(away) * np.where(np.abs(away) > 0.08, 0.08 + (np.abs(away) - 0.08) * 0.2, np.abs(away))
    p[:, 2] += (close - away) * below * (1 - 0.7 * shin)
    cloak = (on("chest", "upper_chest", "clavicle", "neck", "upper_arm") > 0.3) & (p[:, 1] < hip[1])
    p[cloak, 1] = hip[1] - (hip[1] - p[cloak, 1]) * 0.15
    return p, weights


def clenched(p, n, weights, order, joint, left, right):
    """The fingers closed round something; everything here is at rest."""
    rest, ways, p, n = p, n, p.copy(), n.copy()
    at = lambda name: joint[order.index(name)]

    def spun(axis, degrees):
        return np.array(Matrix.Rotation(math.radians(degrees), 3, Vector(axis)))
    for side in ("l",) * left + ("r",) * right:
        across = at(f"index_01_{side}") - at(f"pinky_01_{side}")
        across /= np.linalg.norm(across)
        out = at(f"middle_01_{side}") - at(f"hand_{side}")
        palm = np.cross(across, out)
        palm *= np.sign(palm @ (at(f"thumb_03_{side}") - at(f"hand_{side}"))) / np.linalg.norm(palm)
        sign = 1 if np.cross(across, out) @ palm > 0 else -1
        for finger, bends in (("index", (68, 92, 58)), ("middle", (72, 95, 60)), ("ring", (75, 95, 60)), ("pinky", (78, 92, 58)), ("thumb", (18, 30, 42))):
            axis = across
            if finger == "thumb":  # it lies down over the others
                along = at(f"thumb_03_{side}") - at(f"thumb_01_{side}")
                axis = np.cross(along, out * 0.35 - across * np.linalg.norm(out) + palm * np.linalg.norm(out) * 0.6) * sign
                axis /= np.linalg.norm(axis)
            turn, moved_to = np.eye(3), at(f"{finger}_01_{side}").copy()
            for k, bend in enumerate(bends, 1):
                name = f"{finger}_0{k}_{side}"
                if k > 1:
                    moved_to = moved_to + turn @ (at(name) - at(f"{finger}_0{k - 1}_{side}"))
                turn = spun(axis * sign, bend) @ turn
                on = weights[:, [i for i, b in enumerate(order) if b == name or (k == 3 and b == f"{finger}_04_{side}")]].sum(1, keepdims=True)
                p += on * ((rest - at(name)) @ turn.T + moved_to - rest)
                n += on * (ways @ turn.T - ways)
    return p, n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)


def turned(m):
    """A turning as (x, y, z, w)."""
    w = math.sqrt(max(0.0, 1 + m[0, 0] + m[1, 1] + m[2, 2])) / 2
    x = math.copysign(math.sqrt(max(0.0, 1 + m[0, 0] - m[1, 1] - m[2, 2])) / 2, m[2, 1] - m[1, 2])
    y = math.copysign(math.sqrt(max(0.0, 1 - m[0, 0] + m[1, 1] - m[2, 2])) / 2, m[0, 2] - m[2, 0])
    z = math.copysign(math.sqrt(max(0.0, 1 - m[0, 0] - m[1, 1] + m[2, 2])) / 2, m[1, 0] - m[0, 1])
    return x, y, z, w


def shaded(shape, faces):
    way = np.zeros_like(shape)
    for a, b, c in faces:
        way[[a, b, c]] += np.cross(shape[b] - shape[a], shape[c] - shape[a])  # Unity's winding, Unity's hand: outwards
    return way / np.maximum(np.linalg.norm(way, axis=1, keepdims=True), 1e-9)


def moment_of(act, f, frames):
    """What is done once ends in its last pose; all else comes back to its first."""
    return f / (frames - 1) if act == "draw" else f / frames


def record(look, rig, body, figures, moves, clips, crowd, bodies, atlas, atlas_uv, action=None):
    axes = facing(rig) if action is None else None
    world = np.array(rig.matrix_world)
    if action is None:
        basis = np.array([(rig.matrix_world.to_3x3() @ a).normalized()[:] for a in (-axes[0], axes[1], axes[2])])  # Unity's right, up, forward
    else:
        ahead = np.array((rig.matrix_world @ rig.data.bones["head"].head_local - rig.matrix_world @ rig.data.bones["hips"].head_local)[:]) if "hips" in rig.data.bones else np.array((0.0, -1.0, 0.0))
        ahead[2] = 0
        ahead /= np.linalg.norm(ahead)
        basis = np.array([np.cross(ahead, (0, 0, 1.0)), (0, 0, 1.0), ahead])
    # The whole model comes first (level -1).
    was = patches(body.data) if action is None else None
    levels = ([whole(body)] if action is None else []) + [thinned(body, triangles, was) for triangles in (LEVELS if action is None else HORSE_LEVELS)]
    first_level = len(LEVELS) - len(levels)
    sits_there = {name: (act, t) for name, (who, act, t) in CROWD.items() if who == look}
    into_rig = np.array(rig.matrix_world.inverted() @ body.matrix_world)
    bpy.context.collection.objects.unlink(body)  # or it would be worked out anew at every turn of a bone
    order = [b.name for b in rig.data.bones]

    # From here on everything is in the figure's own space: Unity's axes, metres.
    onto = basis @ world[:3, :3]
    tall = (levels[0][0] @ (onto @ into_rig[:3, :3]).T)[:, 1]
    scale = HEIGHT.get(look, 0) / (tall.max() - tall.min()) or 1.0
    size = np.linalg.norm(world[:3, 0])
    turn_into = onto / size
    joint = np.array([np.array(b.matrix_local)[:3, 3] for b in rig.data.bones]) @ onto.T * scale  # at rest
    unrest = np.array([np.linalg.inv(np.array(b.matrix_local)[:3, :3]) for b in rig.data.bones])
    tables = []
    for rest, normals, hangs, index, _, corners in levels:
        p = (np.c_[rest, np.ones(len(rest))] @ into_rig.T)[:, :3] @ onto.T * scale
        n = normals @ into_rig[:3, :3].T @ turn_into.T
        n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)
        weights = hangs_on(hangs, order)
        table = {"up": (p, n, weights)}
        if any(a in SITS for a in CLIPS[look]):
            q, w = seated(p, weights, order, joint[order.index("upper_leg_l")], joint[order.index("lower_leg_l")])
            table["down"] = (q, n, w)
        tables.append(table)

    for act, tilt, high in (("sit", SIT_TILT, SEAT), ("rest", REST_TILT, REST)):
        if act in CLIPS[look]:
            tilt[look] = 0.0
            soles = tables[0]["up"][2][:, [i for i, n in enumerate(order) if n.startswith(("foot", "toe"))]].sum(1) > 0.5
            for _ in range(4):
                set_pose(rig, axes, *moved(look, act, 0), 1 / (size * scale))
                bones = np.array([np.array(rig.pose.bones[n].matrix) for n in order])
                flesh = tables[0]["up"]
                turns = np.einsum("ij,bjk,kl->bil", turn_into, np.einsum("bij,bjk->bik", bones[:, :3, :3], unrest), turn_into.T)
                place = bones[:, :3, 3] @ onto.T * scale
                y = (np.einsum("vb,bij,vj->vi", flesh[2][soles], turns, flesh[0][soles]) + flesh[2][soles] @ (place - np.einsum("bij,bj->bi", turns, joint)))[:, 1]
                tilt[look] += 2.2 * (place[order.index("upper_leg_l"), 1] - y.min() - FLESH - high) * 1.0
            print(f"  {look} {act}: tilt {tilt[look]:.3f}, sits {place[order.index('upper_leg_l'), 1] - y.min() - FLESH:.3f} m high", flush=True)

    names = [n for n in (*ORDER, "hand_l", "hand_r") if n in order]
    if action is None and len(names) != len(ORDER) + 2:
        raise SystemExit(f"{look} lacks a bone that RomanCloseUp counts on")
    made = {"order": order, "names": names, "goes_with": {}}
    for bone in rig.data.bones if action is None else ():
        up = bone
        while up is not None and up.name not in names:
            up = up.parent
        made["goes_with"][bone.name] = up.name if up is not None else "hips"
    for act, (frames, seconds) in CLIPS[look].items():
        turns, joints_at = [], []
        for f in range(frames):
            if action is not None:
                first, last = action.frame_range
                at = first + (last - first) * f / frames
                bpy.context.scene.frame_set(int(at), subframe=at % 1)
            else:
                moment = moment_of(act, f, frames)
                set_pose(rig, axes, *moved(look, act, moment), 1 / (size * scale))
                if closed(look, act)[1] and (look == "guard" or look in ARMED):
                    ahead = lambda v: np.array(v) @ onto.T
                    arm = ahead(rig.pose.bones["hand_r"].head - rig.pose.bones["lower_arm_r"].head)
                    haft = np.array(out_of_the_fist(arm / np.linalg.norm(arm)))
                    if look == "guard":
                        haft = np.array((0.05, 0.08, 1.0) if act in ("run", "rage") else (-0.02, 1, 0.04))
                    elif act == "draw":
                        hips = np.array((turn_into @ np.array(rig.pose.bones["hips"].matrix)[:3, :3] @ unrest[order.index("hips")]) @ turn_into.T)
                        a, b, c = AT_SIDE[1]
                        k = drawing(moment)[2]
                        haft = hips @ np.array((-a, b, c)) * (1 - k) + haft * k
                    gripped(rig, axes, haft)
            bones = np.array([np.array(rig.pose.bones[n].matrix) for n in order])
            turns.append(np.einsum("ij,bjk,kl->bil", turn_into, np.einsum("bij,bjk->bik", bones[:, :3, :3], unrest), turn_into.T))
            place = bones[:, :3, 3] @ onto.T * scale
            joints_at.append(place - (place[order.index("hips")] if action is None else -world[:3, 3] @ basis.T * scale))
        way = "down" if act in SITS else "up"
        fists = closed(look, act) if action is None else (False, False)
        if any(fists):
            way = f"fists {fists}"
            for table in tables:
                if way not in table:
                    p, n, weights = table["up"]
                    table[way] = (*clenched(p, n, weights, order, joint, *fists), weights)

        def posed(level, f):
            rest, normals, weights = tables[level][way]
            blend = np.einsum("vb,bij->vij", weights, turns[f])
            shift = weights @ (joints_at[f] - np.einsum("bij,bj->bi", turns[f], joint))
            return np.einsum("vij,vj->vi", blend, rest) + shift, np.einsum("vij,vj->vi", blend, normals)

        # Between two steps a runner is off the ground: he does not drop to it.
        deepest = min(posed(0, f)[0][:, 1].min() for f in range(frames)) if act == "run" else 0

        def ground_under(p):
            return min(p[:, 1].min(), deepest + 0.045) if act == "run" else p[:, 1].min()

        def holding(p, f, ground):
            """Where what he holds is, once he stands on the ground."""
            joints = {name: joints_at[f][order.index(name)] - np.array((0, ground, 0)) for name in ("hand_r", "hand_l", "lower_arm_r", "lower_arm_l", "upper_arm_r", "head", "hips")}
            joints["hips_turn"], joints["moment"] = turns[f][order.index("hips")], moment_of(act, f, frames)
            over = np.abs(p[:, 0] - joints["head"][0]) < 0.09
            joints["crown"] = np.array((joints["head"][0], p[over, 1].max() - ground, joints["head"][2] + 0.02))
            return joints

        for name, (doing, t) in sits_there.items():
            if doing == act:
                p, _ = posed(0, int(t * frames))
                p[:, 1] -= p[:, 1].min() + (SEAT if act in SITS else 0)
                crowd += crowd_figure(name, p, joints_at[int(t * frames)][order.index("neck")][1] - posed(0, int(t * frames))[0][:, 1].min() - (SEAT if act in SITS else 0), levels[0], atlas)

        for level, (_, _, _, index, texture, corners) in enumerate(levels, first_level):
            if level < 0:
                write_move(look, act, seconds, frames, way, levels[0], tables[0][way], joint, turns, joints_at, posed, holding, ground_under, made, figures, moves, atlas_uv)
                continue
            count = frames if level < 2 and act in FULL else frames // 2
            things = held(look, act, level)
            uvs, skinny, places = list(texture), list(corners[0]), len(tables[level - first_level][way][0])
            index = list(index)
            for shape, faces, part, *_ in things:
                first = len(uvs)
                uvs += [atlas_uv[part]] * len(shape)
                index += range(places, places + len(shape))
                places += len(shape)
                skinny += [first + i for face in faces for i in face]
            rows = []
            for f in range(count):
                p, n = posed(level - first_level, f * frames // count)
                ground = ground_under(p)
                joints = holding(p, f * frames // count, ground) if action is None else {}
                p[:, 1] -= ground
                n = n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-6)
                for shape, faces, _, where, _ in things:
                    at, axis = where(joints)
                    p, n = np.concatenate([p, shape @ axis.T + at]), np.concatenate([n, shaded(shape, faces) @ axis.T])
                row = np.zeros(len(p), np.dtype([("p", "<i2", 3), ("n", "i1", 3)]))
                row["p"], row["n"] = np.round(np.clip(p, -2.7, 2.7) * 12000), np.round(n * 127)
                rows.append(row.tobytes())
            head = struct.pack("<BBBBfHHHH", LOOKS.index(look), ACTS.index(act), level, count, seconds, len(uvs), places, len(skinny), len(corners[1]))
            clips.append(head + np.c_[index, np.round(np.array(uvs) * 65535)].astype("<u2").tobytes() + np.array(skinny + corners[1], "<u2").tobytes() + b"".join(rows))
    if action is None and look != "fighter":  # he has the man's body
        bodies.append(whole_body(look, order, joint, levels[0], tables[0]["up"]))
    print(look, [f"{len(l[4])} points {(len(l[5][0]) + len(l[5][1])) // 3} triangles ({len(l[5][1]) // 3} cloth)" for l in levels], flush=True)


def crowd_figure(name, p, neck, model, atlas):
    """A figure of the public, as text: a closed skin over the pose, thinned out, every point with the colour the model has there."""
    _, _, _, index, texture, corners = model
    size = atlas.shape[0]
    drawn = np.array(corners[0] + corners[1]).reshape(-1, 3)
    solid = [Vector(q) for q in p[:, (0, 2, 1)].tolist()]  # Blender turns right-handed: the same picture with y and z swapped
    tree = BVHTree.FromPolygons(solid, index[drawn].tolist())
    uv = np.array(texture)
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata([q[:] for q in solid], [], index[drawn][:, ::-1].tolist())
    shut = bmesh.new()  # skirts and sleeves are open at the end, and what is open has no inside to make a skin round
    shut.from_mesh(mesh)
    bmesh.ops.remove_doubles(shut, verts=shut.verts, dist=1e-4)
    bmesh.ops.holes_fill(shut, edges=[e for e in shut.edges if e.is_boundary], sides=0)
    shut.to_mesh(mesh)
    shut.free()
    skin = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(skin)
    close = skin.modifiers.new("skin", "REMESH")
    close.mode, close.use_smooth_shade = "VOXEL", True
    text = []
    for level, triangles in enumerate(CROWD_LEVELS):
        close.voxel_size, close.show_viewport = (0.016, 0.02, 0.026)[level], True
        full = bpy.data.meshes.new_from_object(skin.evaluated_get(bpy.context.evaluated_depsgraph_get()))
        over = bpy.data.objects.new(name, full)
        bpy.context.collection.objects.link(over)
        fine = over.vertex_groups.new(name="fine")
        for v in full.vertices:
            fine.add([v.index], 0.5 if v.co.z > neck and abs(v.co.x) < 0.16 else 1.0, "REPLACE")
        thin = over.modifiers.new("thin", "DECIMATE")
        thin.ratio, thin.use_collapse_triangulate, thin.vertex_group, thin.vertex_group_factor = triangles / (len(full.polygons) * 2), True, "fine", CROWD_HEAD
        small = bpy.data.meshes.new_from_object(over.evaluated_get(bpy.context.evaluated_depsgraph_get()))
        small.calc_loop_triangles()
        who, act, moment = CROWD[name]
        text.append(f"figure {name} {level} {len(small.vertices)} {len(small.loop_triangles)} {LOOKS.index(who)} {ACTS.index(act)} {moment}")
        for v in small.vertices:
            near, _, i, _ = tree.find_nearest(v.co)
            a, b, c = (solid[index[k]] for k in drawn[i])
            at = barycentric_transform(near, a, b, c, *(Vector((*uv[k], 0)) for k in drawn[i]))
            colour = atlas[int(np.clip((1 - at.y) * size, 0, size - 1)), int(np.clip(at.x * size, 0, size - 1))] * 127.5
            text.append(" ".join(str(int(round(float(x)))) for x in (v.co.x * 1000, v.co.z * 1000, v.co.y * 1000, v.normal.x * 127, v.normal.z * 127, v.normal.y * 127, *colour, i * 3 >= len(corners[0]))))
        text += [f"{t.vertices[0]} {t.vertices[2]} {t.vertices[1]}" for t in small.loop_triangles]
        print(f"  {name} {level}: {len(small.loop_triangles)} triangles, {sum(all(small.vertices[v].co.z > neck for v in t.vertices) for t in small.loop_triangles)} above the neck", flush=True)
        bpy.data.objects.remove(over)
    bpy.data.objects.remove(skin)
    return text


def rows_of(p, n, bone, share, uv):
    row = np.zeros(len(p), np.dtype([("p", "<i2", 3), ("n", "i1", 3), ("b", "u1", 4), ("w", "u1", 4), ("u", "<u2", 2)]))
    row["p"], row["n"], row["b"], row["w"], row["u"] = np.round(p * 12000), np.round(n * 127), bone, share, np.round(uv * 65535)
    return row.tobytes()


def heaviest(w):
    """The four bones that pull most at each point, and how much, in 1/255."""
    best = np.argsort(-w, axis=1)[:, :4]
    share = np.take_along_axis(w, best, 1)
    share /= share.sum(1, keepdims=True)
    share = np.round(share * 255)
    share[:, 0] += 255 - share.sum(1)
    return best, share


def whole_body(look, order, joint, model, table):
    """The whole model on all of its own bones."""
    rest, normals, weights = table
    _, _, _, index, texture, corners = model
    best, share = heaviest(weights)
    names = b"".join(struct.pack("<B", len(n)) + n.encode("ascii") for n in order)
    return struct.pack("<BB", LOOKS.index(look), len(order)) + names + struct.pack("<BHHH", len(order), len(index), len(corners[0]), len(corners[1])) + joint.astype("<f4").tobytes() \
        + rows_of(rest[index], normals[index], best[index], share[index], np.array(texture)) + np.array(corners[0] + corners[1], "<u2").tobytes()


def write_move(look, act, seconds, frames, way, model, table, joint, turns, joints_at, posed, holding, ground_under, made, figures, moves, atlas_uv):
    """One movement of the whole model, and the figure that makes it if no other movement has needed that one yet."""
    things = held(look, act, 0)
    rest, normals, weights = table
    # Bones that never turn on their own go with the one they hang on: fingers with the arm, toes with the foot.
    names, order = made["names"], made["order"]
    own = [order.index(n) for n in names]
    if len(names) + len(things) > BONES:
        raise SystemExit("too many bones")
    kind = (way, tuple((t[2], len(t[0]), t[4]) for t in things))
    if kind not in made:
        _, _, _, index, texture, corners = model
        w = np.zeros((len(weights), len(names)), np.float32)
        for b, name in enumerate(order):
            w[:, names.index(made["goes_with"][name])] += weights[:, b]
        best, share = heaviest(w)
        p, n, u, bone, much = [rest[index]], [normals[index]], [np.array(texture)], [best[index]], [share[index]]
        skinny, count = list(corners[0]), len(index)
        for k, (shape, faces, part, _, game) in enumerate(things):
            if game:
                continue  # the real one hangs there
            skinny += [count + i for face in faces for i in face]
            count += len(shape)
            p.append(shape), n.append(shaded(shape, faces)), u.append(np.array([atlas_uv[part]] * len(shape)))
            bone.append(np.tile((len(names) + k, 0, 0, 0), (len(shape), 1))), much.append(np.tile((255, 0, 0, 0), (len(shape), 1)))
        at_rest = np.zeros((BONES, 3), "<f4")
        at_rest[:len(names)] = joint[own]
        made[kind] = len(figures)
        figures.append(struct.pack("<BHHH", BONES, count, len(skinny), len(corners[1])) + at_rest.tobytes() + rows_of(np.concatenate(p), np.concatenate(n), np.concatenate(bone), np.concatenate(much), np.concatenate(u)) + np.array(skinny + corners[1], "<u2").tobytes())
    out = np.zeros((frames, BONES, 7), "<f4")
    out[:, :, 6] = 1
    for f in range(frames):
        p, _ = posed(0, f)
        ground = ground_under(p)
        joints = holding(p, f, ground)
        for k, b in enumerate(own):
            out[f, k, :3], out[f, k, 3:] = joints_at[f][b] - np.array((0, ground, 0)), turned(turns[f][b])
        for k, thing in enumerate(things):
            at, axis = thing[3](joints)
            out[f, len(names) + k, :3], out[f, len(names) + k, 3:] = at, turned(axis)
    moves.append(struct.pack("<BBBBf", LOOKS.index(look), ACTS.index(act), made[kind], frames, seconds) + out.tobytes())


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    atlas, bumped, done = Image.new("RGB", (ATLAS, ATLAS), (128, 110, 90)), Image.new("RGB", (BUMPS, BUMPS), (128, 128, 255)), set()
    figures, moves, clips, crowd, bodies = [], [], [], [], []
    patch, atlas_uv = 128, {}
    for part, (colour, i) in PALETTE.items():
        x, y = 2048 + 1536 + 64, 2048 + 64 + i * patch
        grain = np.random.default_rng(i).normal(1, 0.06, (patch, 1, 1)) * np.random.default_rng(i + 9).normal(1, 0.04, (patch, patch, 1))
        atlas.paste(Image.fromarray(np.clip(np.array(colour) * grain, 0, 255).astype(np.uint8)), (x, ATLAS - y - patch))
        atlas_uv[part] = ((x + patch / 2) / ATLAS, (y + patch / 2) / ATLAS)
    for look in ("statesman", *(l for l in LOOKS if l != "statesman")):  # his head is on other shoulders too
        bpy.ops.wm.read_factory_settings(use_empty=True)
        if look == "horse":
            rig, body, action = horse(atlas, bumped)
            record(look, rig, body, figures, moves, clips, crowd, bodies, None, atlas_uv, action)
            continue
        rig, body = dressed(look, atlas, bumped, done)
        small = np.asarray(atlas.resize((ATLAS // 16, ATLAS // 16), Image.BOX), np.float32) / 255  # a point stands for a patch of cloth
        record(look, rig, body, figures, moves, clips, crowd, bodies, np.where(small <= 0.04045, small / 12.92, ((small + 0.055) / 1.055) ** 2.4), atlas_uv)
    data = b"FOLK" + b"".join([struct.pack("<ii", 3, len(figures)), *figures, struct.pack("<i", len(moves)), *moves, struct.pack("<i", len(clips)), *clips, struct.pack("<i", len(bodies)), *bodies])
    (OUT / "StreetFolk.bytes").write_bytes(data)
    (OUT / "Spectators.txt").write_text("# The public of the colosseum, made by scripts/gen-street-folk.py\n" + "\n".join(crowd) + "\n")
    atlas.save(OUT / "T_StreetFolk_BaseColor.jpg", quality=90, subsampling=0)
    bumped.save(OUT / "T_StreetFolk_Normal.png")
    print("StreetFolk.bytes", len(data) // 1024, "KB,", len(figures), "figures,", len(moves), "moves,", len(clips), "clips")


if __name__ == "__main__":
    main()
